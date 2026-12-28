"""lint/update-tool.sh, the release's update of the last release under its own hooks, with stand-ins for `dotnet`, `curl` and dydo."""
import json
import os
import platform
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

from workflow_fixtures import ROOT

PUBLISHED = ("1.0.14", "3.6.0", "4.0.0-rc.1", "4.0.0")
HOOKS = {".claude/settings.json": "dydo guard --host claude", ".codex/hooks.json": "dydo guard"}
# Puts the old dydo into the tool folder, or on an update the new one, and tells the version that is there.
DOTNET = """#!/bin/sh
echo "$@" >> "$STAND/calls"
case "$2" in
  install) mkdir "$5"; cp "$STAND/old" "$5/dydo"; echo "$7" > "$5/version" ;;
  update) cp "$STAND/new" "$5/dydo"; cat "$STAND/updated" > "$5/version" ;;
  list) echo "Package Id  Version  Commands"; echo "dydo  $(cat "$4/version")  dydo" ;;
esac
"""
CURL = """#!/bin/sh
cat "$STAND/index.json"
"""
# `init all` writes the hooks; `guard` gives {harmless} to git status and {harmful} to anything else, then ends with {code}.
DYDO = """#!/bin/sh
if [ "$1" = init ]; then cp -r "$STAND/hooks/." .; exit; fi
if grep -q 'git status'; then printf '%s' '{harmless}'; else printf '%s' '{harmful}'; fi
exit {code}
"""
DENY = '{"hookSpecificOutput":{"permissionDecision":"deny"}}'


def dydo(harmless="", harmful=DENY, code=0):
    return DYDO.format(harmless=harmless, harmful=harmful, code=code)


@unittest.skipUnless(platform.system() == "Linux", "the stand-ins are shell scripts")
class UpdateToolTests(unittest.TestCase):
    def update(self, new=None, updated="4.0.1", published=PUBLISHED, hooks=None):
        """The script on a 4.0.1 package folder: what the update installs, the version it leaves, what nuget.org lists, the old release's hooks."""
        stand = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, stand)
        self.calls = stand / "calls"
        for name in ("bin", "packages", "hooks/.claude", "hooks/.codex"):
            (stand / name).mkdir(parents=True)
        for name in ("dydo.4.0.1.nupkg", "dydo.any.4.0.1.nupkg", "dydo.linux-x64.4.0.1.nupkg"):
            (stand / "packages" / name).touch()
        for path, command in (HOOKS if hooks is None else hooks).items():
            entries = [{"matcher": "Edit|Bash", "hooks": [{"type": "command", "command": command}]}] if command else []
            (stand / "hooks" / path).write_text(json.dumps({"hooks": {"PreToolUse": entries}}), encoding="utf-8")
        (stand / "index.json").write_text(json.dumps({"versions": published}), encoding="utf-8")
        (stand / "updated").write_text(updated, encoding="utf-8")
        for path, text in (("bin/dotnet", DOTNET), ("bin/curl", CURL), ("old", dydo()), ("new", new or dydo())):
            (stand / path).write_text(text, encoding="utf-8")
            (stand / path).chmod(0o755)
        return subprocess.run(["bash", str(ROOT / "lint/update-tool.sh"), str(stand / "packages")], capture_output=True, text=True, check=False,
                              env={"PATH": f"{stand / 'bin'}:{os.environ['PATH']}", "STAND": str(stand)})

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
                                 ("it is no program", "\0", "does not")):
            with self.subTest(case=case):
                self.refused(f"with dydo 4.0.1, 'dydo guard --host claude' {words}", new=new)
        self.refused("the update from 4.0.0 to 4.0.1 left dydo 4.0.0", updated="4.0.0")

    def test_what_would_leave_the_update_untested_is_refused(self):
        """Job: edge: DYD-4978, without an older release or without a hook the check would pass over nothing."""
        self.refused("nuget.org has no dydo below 4.0.1", published=("4.0.1", "4.0.2"))
        for path in HOOKS:
            with self.subTest(path=path):
                self.refused(f"{path} of dydo 4.0.0 names no hook command", hooks={**HOOKS, path: ""})


if __name__ == "__main__":
    unittest.main()
