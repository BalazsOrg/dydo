"""The runner's manifest: its schema, each stack's contract, and whether a row can run."""
import json
import os
import shutil
import sys
from pathlib import Path, PureWindowsPath

CAPS = ("test", "static", "coverage", "mutation")
EXITS = {"passed": 0, "failed": 1, "unavailable": 2, "invalid": 2, "interrupted": 130}


class ContractError(Exception):
    pass


def contained(root, value):
    if not isinstance(value, str) or not value or any(c in value for c in "<>") or Path(value).is_absolute() or PureWindowsPath(value).is_absolute():
        return None
    try:
        path = (root / value).resolve()
        path.relative_to(root)
        return path
    except ValueError:
        return None


def read_manifest(path):
    try:
        value = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, UnicodeError, json.JSONDecodeError) as error:
        raise ContractError(f"invalid JSON manifest: {error}") from error
    if not isinstance(value, dict) or type(value.get("schema")) is not int or value["schema"] != 1:
        raise ContractError("schema must be the integer 1")
    if set(value) != {"schema", "artifactRoot", "stacks"}:
        raise ContractError("manifest requires schema, artifactRoot and stacks")
    stacks = value["stacks"]
    if not isinstance(stacks, list) or not stacks:
        raise ContractError("stacks field must be a nonempty array")
    names = [item.get("name") if isinstance(item, dict) else None for item in stacks]
    if any(not isinstance(name, str) or not name for name in names):
        raise ContractError("every stack needs a nonempty name")
    if len(set(names)) != len(names):
        raise ContractError("duplicate stack names")
    return value


def result(stack, capability, state, **values):
    item = {"stack": stack.get("name", "unknown"), "capability": capability, "state": state,
            "argv": [], "cwd": stack.get("cwd", ""), "isolation": stack.get("isolation"),
            "environment": {}, "childExit": None, "resultExit": EXITS[state], "artifacts": []}
    item.update(values)
    return item


def stack_error(stack, root):
    if not isinstance(stack, dict) or set(stack) != {"name", "kind", "cwd", "isolation", "capabilities"}:
        return "stack must have exactly name, kind, cwd, isolation and capabilities"
    if not isinstance(stack["kind"], str) or not stack["kind"] or not contained(root, stack["cwd"]) or not contained(root, stack["cwd"]).is_dir():
        return "stack kind and repository-contained cwd are required"
    isolation = stack["isolation"]
    if not isinstance(isolation, dict) or set(isolation) != {"requirement", "evidence"}:
        return "malformed isolation"
    if isolation["requirement"] not in ("in-place", "git-worktree-copy-working-changes", "per-run-artifacts"):
        return "unknown isolation requirement"
    if not isinstance(stack["capabilities"], dict) or set(stack["capabilities"]) != set(CAPS):
        return "capabilities must contain exactly test, static, coverage and mutation"


def evidence_error(stack, root):
    evidence = stack["isolation"]["evidence"]
    requirement = stack["isolation"]["requirement"]
    if not isinstance(evidence, dict) or not isinstance(evidence.get("state"), str):
        return "invalid", "malformed configured evidence"
    if evidence["state"] == "unavailable" and set(evidence) == {"state", "reason"}:
        reason = evidence.get("reason")
        return ("unavailable", reason) if isinstance(reason, str) and reason else ("invalid", "unavailable evidence requires reason")
    if evidence["state"] != "verified":
        return "invalid", "evidence state must be verified or unavailable"
    if requirement == "in-place":
        return ("passed", None) if evidence.get("kind") == "direct" and set(evidence) == {"state", "kind"} else ("invalid", "verified in-place evidence requires kind direct")
    path = contained(root, evidence.get("path"))
    return ("passed", None) if evidence.get("kind") == "adapter" and set(evidence) == {"state", "kind", "path"} and path and path.is_file() else ("invalid", "verified isolation requires a repository-contained adapter")


def valid_unavailable(config):
    return (isinstance(config, dict) and config.get("state") == "unavailable"
            and isinstance(config.get("reason"), str) and bool(config["reason"])
            and set(config) <= {"state", "reason", "exampleArgv"}
            and ("exampleArgv" not in config or isinstance(config["exampleArgv"], list)
                 and all(isinstance(item, str) and item for item in config["exampleArgv"])))


def resolve_executable(value, working_directory):
    executable = Path(value)
    if not executable.is_absolute() and ("/" in value or os.sep in value):
        executable = (working_directory / executable).resolve()
    search_path = None
    if sys.platform == "win32" and executable.parent == Path("."):
        search_path = os.pathsep.join((str(working_directory), os.environ.get("PATH", "")))
    return shutil.which(str(executable), path=search_path)


def suite_verdict_error(declaration):
    if not isinstance(declaration, dict) or set(declaration) != {"exit", "failure"}:
        return "invalid suite verdict declaration"
    exit_path = declaration["exit"]
    if not isinstance(exit_path, list) or not exit_path or not all(isinstance(item, str) and item for item in exit_path):
        return "invalid suite verdict declaration"
    failure = declaration["failure"]
    if not isinstance(failure, list) or len(failure) < 2:
        return "invalid suite verdict declaration"
    if not all(isinstance(item, str) and item for item in failure[:-1]):
        return "invalid suite verdict declaration"
    matcher = failure[-1]
    if (not isinstance(matcher, dict) or not matcher
            or not all(isinstance(key, str) and key for key in matcher)
            or not all(type(value) in (str, int, bool) for value in matcher.values())):
        return "invalid suite verdict declaration"
    return None


def command_argv_error(command):
    if not isinstance(command, dict) or set(command) != {"kind", "argv"} or command["kind"] not in ("argv", "current-python"):
        return "command kind must be argv or current-python"
    argv = command["argv"]
    if not isinstance(argv, list) or not argv or not all(isinstance(x, str) and x for x in argv):
        return "command argv must be a nonempty array of strings"
    if any("\x00" in item for item in argv):
        return "command argv cannot contain NUL"
    if any("<" in x or ">" in x for x in argv):
        return "command vector contains an angle placeholder"
    return None


def artifacts_error(artifacts, root):
    if not isinstance(artifacts, list):
        return "artifacts must be an array"
    for item in artifacts:
        if not isinstance(item, dict) or set(item) != {"path", "required"} or not isinstance(item["required"], bool) or not contained(root, item["path"]):
            return "artifact requires contained path and required boolean"
    return None


def configured_command(config, root, capability):
    if "suiteVerdict" in config and capability != "coverage":
        return None, None, None, "invalid suite verdict declaration"
    if set(config) - {"suiteVerdict"} != {"state", "command", "artifacts"}:
        return None, None, None, "configured capability requires command and artifacts and forbids reason"
    error = command_argv_error(config["command"])
    if error:
        return None, None, None, error
    artifacts = config["artifacts"]
    error = artifacts_error(artifacts, root)
    if error:
        return None, None, None, error
    if capability != "test" and not any(item["required"] for item in artifacts):
        return None, None, None, f"configured {capability} requires a required artifact"
    if "suiteVerdict" in config:
        error = suite_verdict_error(config["suiteVerdict"])
        if error:
            return None, None, None, error
        if sum(1 for item in artifacts if item["required"]) != 1:
            return None, None, None, "invalid suite verdict declaration"
    return config["command"]["kind"], config["command"]["argv"], artifacts, None


def mutation_command(argv, since, inspection):
    if argv.count("{base}") != 1 or any("{base}" in item and item != "{base}" for item in argv):
        return None, "mutation requires exactly one argv element equal to {base} and no substring occurrence"
    if not since and not inspection:
        return None, "mutation requires --since BASE"
    if since is not None:
        argv = [since if item == "{base}" else item for item in argv]
    return argv, None


def command_error(capability, config, root, working_directory, since, inspection=False):
    if not isinstance(config, dict) or config.get("state") not in ("configured", "unavailable"):
        return None, None, "invalid capability state"
    if config["state"] == "unavailable":
        if valid_unavailable(config):
            return None, None, config["reason"]
        return None, None, "unavailable capability requires reason and forbids command and artifacts"
    kind, argv, artifacts, error = configured_command(config, root, capability)
    if error:
        return None, None, error
    if capability == "mutation":
        argv, error = mutation_command(argv, since, inspection)
        if error:
            return None, None, error
    elif any("{base}" in item for item in argv):
        return None, None, "{base} is only valid for mutation"
    actual = [sys.executable, *argv] if kind == "current-python" else list(argv)
    if kind == "argv" and not resolve_executable(actual[0], working_directory):
        return None, None, f"missing executable: {actual[0]}"
    return actual, artifacts, None


def prepare_row(stack, capability, root, since=None, inspection=False):
    error = stack_error(stack, root)
    if error:
        return None, None, "invalid", error
    config = stack["capabilities"][capability]
    working_directory = contained(root, stack["cwd"])
    argv, artifacts, error = command_error(capability, config, root, working_directory, since, inspection)
    if error and not valid_unavailable(config):
        return None, None, "invalid", error
    state, reason = evidence_error(stack, root)
    if state != "passed":
        return None, None, state, reason
    if error:
        return None, None, "unavailable", error
    return argv, artifacts, "configured", None
