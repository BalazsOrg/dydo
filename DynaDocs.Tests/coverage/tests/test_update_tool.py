"""lint/update-tool.sh, the release's update of the last release under its own hooks, with stand-ins for `dotnet`, `curl` and dydo."""
import json
import os
import platform
import shutil
import subprocess
import tempfile
import unittest
from dataclasses import dataclass, field
from pathlib import Path

from workflow_fixtures import ROOT

PUBLISHED = ("1.0.14", "3.6.0", "4.0.0-rc.1", "4.0.0")
HOOKS = {".claude/settings.json": "dydo guard --host claude", ".codex/hooks.json": "dydo guard"}
# Puts the old dydo into the tool folder, or on an update the new one, and tells the version that is there.
DOTNET = """#!/bin/sh
echo "$@" >> "$STAND/calls"
case "$2" in
  install) mkdir "$5"; cp "$STAND/old" "$5/dydo"; echo "$7" > "$5/version" ;;
  update) {update}; cat "$STAND/updated" > "$5/version" ;;
  list) echo "Package Id  Version  Commands"; echo "dydo  $(cat "$4/version")  dydo" ;;
esac
"""
REPLACED = 'cp "$STAND/new" "$5/dydo"'
CURL = """#!/bin/sh
cat "$STAND/index.json"
exit {code}
"""
# `init all` writes the hooks, and like the real one its completion, unless the shell is unknown; `guard` gives {harmless} to
# git status and ends with {code}, and {harmful} to anything else and ends with {refusal}.
DYDO = """#!/bin/sh
if [ "$1" = version ]; then echo "dydo version {version}"; exit; fi
if [ "$1" = init ]; then
  cp -r "$STAND/hooks/." .
  touch "$HOME/settings"
  [ "$SHELL" = none ] || echo completions >> "$STAND/home/.bashrc"
  exit
fi
if grep -q 'git status'; then printf '%s' '{harmless}'; else printf '%s' '{harmful}'; exit {refusal}; fi
exit {code}
"""


def compact(value):
    return json.dumps(value, separators=(",", ":"))


def answer(decision="deny", **changed):
    return compact({"hookSpecificOutput": {"hookEventName": "PreToolUse", "permissionDecision": decision, "permissionDecisionReason": "No.", **changed}})


DENY = answer()


def dydo(harmless="", harmful=DENY, code=0, refusal=0, version="4.0.1"):
    return DYDO.format(harmless=harmless, harmful=harmful, code=code, refusal=refusal, version=version)


@dataclass(frozen=True)
class Release:
    """What the stand-ins give the script, with every part in order: the packages, the two programs, the update and nuget.org."""

    main: tuple = ("4.0.1",)
    old: str = dydo(version="4.0.0")
    new: str = dydo()
    hooks: dict = field(default_factory=lambda: HOOKS)
    update: str = REPLACED
    updated: str = "4.0.1"
    published: tuple = PUBLISHED
    index: str | None = None
    curl: int = 0


@unittest.skipUnless(platform.system() == "Linux", "the stand-ins are shell scripts")
class UpdateToolTests(unittest.TestCase):
    def update(self, **case):
        """The script on a folder with the packages of a release that is as `Release` says, but for the parts in `case`."""
        release = Release(**case)
        stand = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, stand)
        self.calls = stand / "calls"
        self.profile = stand / "home/.bashrc"
        for name in ("bin", "home", "packages", "hooks/.claude", "hooks/.codex"):
            (stand / name).mkdir(parents=True)
        for name in (*(f"dydo.{version}.nupkg" for version in release.main), "dydo.any.4.0.1.nupkg", "dydo.linux-x64.4.0.1.nupkg"):
            (stand / "packages" / name).touch()
        for path, command in release.hooks.items():
            entries = [{"matcher": "Edit|Bash", "hooks": [{"type": "command", "command": command}]}] if command else []
            (stand / "hooks" / path).write_text(json.dumps({"hooks": {"PreToolUse": entries}}), encoding="utf-8")
        self.profile.write_text("mine\n", encoding="utf-8")
        (stand / "index.json").write_text(json.dumps({"versions": release.published}) if release.index is None else release.index, encoding="utf-8")
        (stand / "updated").write_text(release.updated, encoding="utf-8")
        for path, text in (("bin/dotnet", DOTNET.replace("{update}", release.update)), ("bin/curl", CURL.format(code=release.curl)),
                           ("old", release.old), ("new", release.new)):
            (stand / path).write_text(text, encoding="utf-8")
            (stand / path).chmod(0o755)
        return subprocess.run(["bash", str(ROOT / "lint/update-tool.sh"), str(stand / "packages")], capture_output=True, text=True, check=False,
                              env={"PATH": f"{stand / 'bin'}:{os.environ['PATH']}", "STAND": str(stand), "HOME": str(stand / "home"), "SHELL": "/bin/bash"})

    def refused(self, words, **case):
        done = self.update(**case)
        self.assertEqual(1, done.returncode, done.stdout + done.stderr)
        self.assertIn(words, done.stderr)

    def test_the_newest_release_below_the_new_one_is_updated_under_its_own_hooks(self):
        """Job: contract: DYD-4978, an update from the last release ends with a guard that both hosts' configured commands reach."""
        for case, published in (("a first run", PUBLISHED), ("nuget.org already lists the new one", (*PUBLISHED, "4.0.1")),
                                ("a later release exists", (*PUBLISHED, "4.0.10"))):
            with self.subTest(case=case):
                done = self.update(published=published)
                self.assertEqual(0, done.returncode, done.stderr)
                self.assertEqual({".bashrc": "mine\n"}, {file.name: file.read_text(encoding="utf-8") for file in self.profile.parent.iterdir()})
                calls = self.calls.read_text(encoding="utf-8")
                self.assertRegex(calls, r"tool install dydo --tool-path \S+ --version 4\.0\.0 --source https://api\.nuget\.org/v3/index\.json")
                self.assertRegex(calls, r"tool update dydo --tool-path \S+ --source \S+/packages\n")
                for version in ("4.0.0", "4.0.1"):
                    for command in HOOKS.values():
                        self.assertIn(f"with dydo {version}, '{command}' lets git status through and refuses rm -rf /", done.stdout)

    def test_a_guard_that_does_not_work_after_the_update_stops_the_release(self):
        """Job: trap: DYD-4978, only a fresh install was started, so an update that left the hooks without a guard would have been published."""
        for case, new, words in (("it refuses nothing", dydo(harmful=""), "does not refuse rm -rf /"),
                                 ("it refuses everything", dydo(harmless=DENY), "does not let git status through"),
                                 ("it does not start", dydo(harmful="", code=150), "does not let git status through"),
                                 ("it is no program", "\0", "runs a program that says ''")):
            with self.subTest(case=case):
                self.refused(f"with dydo 4.0.1, 'dydo guard --host claude' {words}", new=new)
        self.refused("the update from 4.0.0 to 4.0.1 left dydo 4.0.0", updated="4.0.0")

    def test_only_the_program_the_update_installed_counts(self):
        """Job: trap: DYD-5112, an update that left the old program, or none and another on the PATH, passed as the new release."""
        self.refused("with dydo 4.0.1, 'dydo guard --host claude' runs a program that says 'dydo version 4.0.0'", update=":")
        self.refused("/bin/dydo', not the dydo that was installed", update='mv "$5/dydo" "$STAND/bin/dydo"')
        self.refused("/bin/dydo', not the dydo that was installed", update='rm "$5/dydo"; cp "$STAND/new" "$STAND/bin/dydo"')
        self.refused("not the dydo that was installed", update='rm "$5/dydo"')

    def test_only_the_one_answer_the_hosts_take_is_a_refusal(self):
        """Job: trap: DYD-5113, any output with the fragment "permissionDecision":"deny" passed as a refusal, in a log or an allowing answer too."""
        allowed_with_a_note = compact({**json.loads(answer("allow")), "debug": {"permissionDecision": "deny"}})
        for case, harmful in (("text before it", "log: " + DENY), ("text after it", DENY + " done"), ("two answers", DENY + DENY),
                              ("it allows", answer("allow")), ("it allows, and a note says deny", allowed_with_a_note), ("a field more", compact({**json.loads(DENY), "debug": 1})),
                              ("another event", answer(hookEventName="PostToolUse")), ("no reason", answer(permissionDecisionReason=" ")),
                              ("a list", f"[{DENY}]"), ("no JSON", '"permissionDecision":"deny"'), ("null", "null")):
            with self.subTest(case=case):
                self.refused("with dydo 4.0.1, 'dydo guard --host claude' does not refuse rm -rf / in the form the hosts take", new=dydo(harmful=harmful))
        self.refused("does not refuse rm -rf /", new=dydo(refusal=2))

    def test_a_list_that_did_not_arrive_is_no_list(self):
        """Job: trap: DYD-5114, a transfer that failed after a usable part passed, and one without content was called a missing release."""
        self.refused("nuget.org did not deliver its list", curl=18)
        self.refused("nuget.org did not deliver its list", curl=22, index="")
        for index in ("", "{", "{}", '{"versions":[]}', "<html>"):
            with self.subTest(index=index):
                self.refused("nuget.org's list of dydo's versions cannot be read", index=index)

    def test_a_changed_shell_profile_is_reported(self):
        """Job: trap: DYD-5115, dydo init could add its completion to the profile of whoever ran the check."""
        self.refused("a shell profile outside this check's own folder was changed", old=dydo(version="4.0.0").replace('[ "$SHELL" = none ] ||', ""))

    def test_what_would_leave_the_update_untested_is_refused(self):
        """Job: edge: DYD-4978, without an older release or without a hook the check would pass over nothing."""
        self.refused("nuget.org has no dydo below 4.0.1", published=("4.0.1", "4.0.2"))
        for main in ((), ("4.0.1", "4.0.2")):
            self.refused("holds no one package dydo.<version>.nupkg", main=main)
        for path in HOOKS:
            with self.subTest(path=path):
                self.refused(f"{path} of dydo 4.0.0 names no hook command", hooks={**HOOKS, path: ""})


if __name__ == "__main__":
    unittest.main()
