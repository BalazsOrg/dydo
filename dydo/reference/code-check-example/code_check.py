#!/usr/bin/env python3
"""Run this project's declared tests and assurance gates without a shell.

The runner is this file and the code_check_*.py modules beside it; code_check.json is its manifest.
"""
import json
import subprocess
import sys
import time
import uuid
from pathlib import Path

# `python -I`, `-P` and PYTHONSAFEPATH leave this folder off the path.
sys.path.insert(0, str(Path(__file__).resolve().parent))
try:
    import code_check_rows
    from code_check_manifest import CAPS, EXITS, ContractError, contained, prepare_row, read_manifest, result
    from code_check_memory import MemoryCap, memory_cap
    from code_check_rows import (CLEANUP_SECONDS, EXECUTION_SECONDS_MAXIMUM, INTERRUPTED_BEFORE_COVERAGE,
                                 WINDOWS_PYTHON_COVERAGE_SECONDS, defer_interrupt, deferral_applies,
                                 install_interrupt_handlers, run_row, suite_verdict)
except ModuleNotFoundError as error:  # Exit 1 would read as a measured failure.
    print(f"Incomplete runner: {error}. Every code_check_*.py file belongs beside {__file__}.", file=sys.stderr)
    sys.exit(2)

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")

HELP = """Usage: code_check.py [--force-run] [operation] [options] [-- native arguments]

Project testing facade. It runs manifest argv vectors directly; it never invokes a shell.
  test --stack NAME [-- ARGS]                run one stack's selected tests
  all [--stack NAME[,NAME]]                  run selected tests (all by default)
  gate static [--stack NAME[,NAME]]
  gate mutation --since BASE [--stack NAME[,NAME]]
  report coverage [--stack NAME[,NAME]]      measure coverage; only failed tests fail it
  gate coverage [--stack NAME[,NAME]]        deprecated alias of report coverage through 4.0.0
  capabilities                               report configuration without execution
  --force-run                                tests, static, coverage for every stack

test requires one stack. all, gate and report default to every declared stack in manifest order.
Native arguments after -- are forwarded only by test. Every started operation writes a result
artifact: <artifactRoot>/run-<unique-id>/result.json, using the adjacent manifest's artifactRoot.
Examples: test --stack dotnet -- --filter FullyQualifiedName~ParserTests
          all --stack frontend,python
          gate mutation --since BASE --stack dotnet
 Exit 0 is pass, 1 measured failure, 2 invalid or unavailable work, and 130 interruption
after adapter cleanup. Results record candidate identity, argv, cwd, isolation, evidence, and artifacts.
Operations that run children are capped at 8G by a Windows job or, with swap off, Linux systemd;
DYDO_MEMORY_MAX may only lower the cap. A reported hit fails the row; Windows reporting is best-effort.
"""


def split_forwarded(args, operation):
    if "--" not in args:
        return args, []
    index = args.index("--")
    if operation != "test":
        raise ContractError("native arguments are only valid for test")
    return args[:index], args[index + 1:]


def request_options(args):
    stacks = since = None
    while args:
        flag = args.pop(0)
        if flag == "--stack" and args and stacks is None:
            stacks = args.pop(0).split(",")
        elif flag == "--since" and args and since is None:
            since = args.pop(0)
        else:
            raise ContractError("invalid operation syntax")
    return stacks, since


DEPRECATED_COVERAGE_ALIAS = "gate coverage is a deprecated alias of report coverage through 4.0.0; use report coverage"


def operation_capability(operation, args):
    """The operation and the capability it names. Coverage is a metric, not a gate (DR 068 G1,
    DYD-2355): `report coverage` measures it, and `gate coverage` is that operation's alias."""
    if operation in ("test", "all"):
        return operation, "test"
    if operation == "report":
        if args[:1] != ["coverage"]: raise ContractError("report requires coverage")
        return operation, args.pop(0)
    if operation != "gate": raise ContractError("invalid operation syntax")
    if not args or args[0] not in CAPS[1:]: raise ContractError("gate requires static or mutation")
    capability = args.pop(0)
    if capability == "coverage":
        print(DEPRECATED_COVERAGE_ALIAS, file=sys.stderr)
        return "report", capability
    return operation, capability


def request(args):
    if args == ["--force-run"]:
        return "force-run", CAPS[:3], None, None, []
    if not args: return None
    if args in (["--help"], ["-h"]): return "help"
    operation = args.pop(0)
    if operation == "capabilities" and not args: return "capabilities", (), None, None, []
    operation, capability = operation_capability(operation, args)
    args, forwarded = split_forwarded(args, operation)
    stacks, since = request_options(args)
    if operation == "test" and (stacks is None or len(stacks) != 1 or not stacks[0]):
        raise ContractError("test requires exactly one --stack NAME")
    if capability == "mutation" and not since: raise ContractError("mutation requires --since BASE")
    if since is not None and capability != "mutation": raise ContractError("--since is only valid for mutation")
    named = operation if capability == "test" else f"{operation} {capability}"
    return named, (capability,), since, stacks, forwarded


def candidate_identity(root):
    safe = ["git", "-c", f"safe.directory={root.as_posix()}"]
    git = subprocess.run([*safe, "rev-parse", "HEAD"], cwd=root, text=True, capture_output=True)
    dirty = subprocess.run([*safe, "status", "--porcelain", "--untracked-files=all"], cwd=root, text=True, capture_output=True)
    return {"commit": git.stdout.strip() if git.returncode == 0 else "unknown",
            "dirty": bool(dirty.stdout) if dirty.returncode == 0 else "unknown"}


def print_capabilities(stacks, root):
    exit_code = 0
    for stack in stacks:
        print(f"{stack['name']}:")
        for capability in CAPS:
            _, _, state, diagnostic = prepare_row(stack, capability, root, inspection=True)
            if state == "invalid":
                exit_code = 2
            reason = f": {diagnostic}" if diagnostic else ""
            print(f"  {capability}: {state}{reason}")
    return exit_code


def artifact_destination(root, value):
    destination = contained(root, value)
    if not destination:
        raise ContractError("artifactRoot must be repository-relative and contained")
    for entry in (destination, *destination.parents):
        if entry.exists() and not entry.is_dir():
            raise ContractError("artifactRoot requires a usable directory destination")
        if entry == root:
            break
    return destination


def prepare_result(destination):
    run = destination / f"run-{int(time.time() * 1000)}-{uuid.uuid4().hex[:8]}"
    run.mkdir(parents=True)
    with (run / "result.tmp").open("x", encoding="utf-8"):
        pass
    return run


def selected_stacks(all_stacks, names):
    available = [item["name"] for item in all_stacks]
    if names is not None and (not names or any(not name or name not in available for name in names)):
        raise ContractError("unknown selected stack")
    return [item for item in all_stacks if names is None or item["name"] in names]


def print_row(current):
    child = f" (child exit {current['childExit']})" if current["childExit"] is not None else ""
    reason = f": {current['reason']}" if current.get("reason") else ""
    print(f"{current['stack']} {current['capability']}: {current['state'].upper()}{child}{reason}", flush=True)


def capped_row(stack, capability, root, since, forwarded, cap):
    """Run one row, judged against the cap; also whether it was interrupted, which stops the run."""
    seconds = EXECUTION_SECONDS_MAXIMUM
    if sys.platform == "win32" and stack["name"] == "python" and capability == "coverage":
        seconds = WINDOWS_PYTHON_COVERAGE_SECONDS
    deadline = time.monotonic() + seconds + CLEANUP_SECONDS
    before = cap.kills()
    current = run_row(stack, capability, root, since, forwarded, deadline)
    return cap.judged(current, before), current["state"] == "interrupted"


def execute_rows(selected, capabilities, root, since, forwarded, cap=None, rows=None):
    """Complete the selected row record, then dispatch unless interrupted.

    Publication recovery can call this with finished rows: it only fills omitted rows when a
    facade signal follows an adapter halt, and the interrupt prevents any further dispatch.
    """
    cap = cap or MemoryCap("unavailable")
    rows = [] if rows is None else rows
    with defer_interrupt():
        plan = []
        for stack in selected:
            deferred = deferral_applies(stack, capabilities, root)
            for capability in capabilities:
                plan.append((stack, capability, deferred))
                if len(rows) < len(plan):
                    reason = INTERRUPTED_BEFORE_COVERAGE if deferred and capability == "test" else "run interrupted before this row"
                    rows.append(cap.annotated(result(stack, capability, "interrupted", reason=reason)))
        execute_plan(plan, rows, root, since, forwarded, cap)
    return rows


def execute_plan(plan, rows, root, since, forwarded, cap):
    """Commit finished rows before reporting them; the enclosing deferral protects those commits."""
    halted = False
    deferred_index = None
    for index, (stack, capability, deferred) in enumerate(plan):
        if code_check_rows.interrupted or halted:
            break
        if deferred and capability == "test":
            deferred_index = index
            continue
        current, halted = capped_row(stack, capability, root, since, forwarded, cap)
        rows[index] = current
        if deferred and capability == "coverage":
            rows[deferred_index] = cap.annotated(suite_verdict(root, stack, current), current)
            print_row(rows[deferred_index])
        print_row(current)
        if halted and not code_check_rows.interrupted:
            # Adapter deadlines and cap findings retain their existing row/aggregate semantics.
            del rows[index + 1:]


def write_result(root, run, operation, selected, rows, candidate, memory=None):
    if not run.resolve().is_relative_to(root):
        raise ContractError("result artifact escapes repository")
    exit_code = 130 if code_check_rows.interrupted else max((EXITS[row["state"]] for row in rows), default=0)
    payload = {"schema": 1, "candidate": candidate, "memoryCap": memory,
               "operation": operation, "selectedStacks": [x["name"] for x in selected], "results": rows, "aggregateExit": exit_code}
    path = run / "result.json"
    pending = run / "result.tmp"
    pending.write_text(json.dumps(payload, indent=2) + "\n", encoding="utf-8")
    pending.replace(path)
    print(f"Aggregate: {exit_code}")
    print(f"Result: {path}"); return exit_code


def run_operation(root, destination, selected, parsed, cap, candidate, rows):
    name, capabilities, since, _, forwarded = parsed
    operation = {"name": name, **({"since": since} if since else {})}
    run = None

    def publish():
        if code_check_rows.interrupted:
            execute_rows(selected, capabilities, root, since, forwarded, cap, rows)
        return write_result(root, run, operation, selected, rows, candidate, cap.record)

    try:
        with defer_interrupt():
            run = prepare_result(destination)
            execute_rows(selected, capabilities, root, since, forwarded, cap, rows)
        exit_code = publish()
        code_check_rows.completed_publication = publish
        return exit_code
    except KeyboardInterrupt:
        code_check_rows.interrupted = True
        if run is None:
            raise
        return publish()


def main(argv=None):
    install_interrupt_handlers()
    args = list(sys.argv[1:] if argv is None else argv)
    path = Path(__file__).with_suffix(".json")
    # A sandbox's empty `.git` mount point names no repository: only a gitfile or a gitdir with HEAD does.
    root = next((parent for parent in Path(__file__).resolve().parents
                 if (parent / ".git").is_file() or (parent / ".git/HEAD").is_file()), path.parent.resolve())
    rows = []
    try:
        parsed = request(args)
        if parsed is None: print(HELP); return 2
        if parsed == "help": print(HELP); return 0
        name, _, _, names, _ = parsed
        data = read_manifest(path)
        destination = artifact_destination(root, data["artifactRoot"])
        selected = selected_stacks(data["stacks"], names)
        if name == "capabilities":
            return print_capabilities(selected, root)
        cap = memory_cap()
        candidate = candidate_identity(root)
        return run_operation(root, destination, selected, parsed, cap, candidate, rows)
    except (ContractError, OSError) as error:
        print(f"Invalid request or artifact destination: {error}", file=sys.stderr)
        return 130 if code_check_rows.interrupted or any(row["state"] == "interrupted" for row in rows) else 2


if __name__ == "__main__":
    sys.exit(main())
