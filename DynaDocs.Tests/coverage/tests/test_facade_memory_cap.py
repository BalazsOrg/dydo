"""The facade's Linux memory cap, driven at its command line over a fixture cgroup tree.

Spec: dydo/reference/coverage-tools-running.md, Memory cap. The cgroup files are the fixture's: the
facade reads them where its bootstrap points (see facade_fixture). `systemd-run` and `systemctl` are
stand-ins on the case's PATH. The stand-in `systemd-run` answers the probe, and for the rerun it
moves the facade into a new scope the way systemd does - by rewriting the self-cgroup file to a
scope that carries the requested limit - before it runs the command it was given.
Windows job objects are not tested (Balazs, 16 Dec)."""
import json
import sys
import unittest

from facade_fixture import FacadeRepository

GIB = 1024 ** 3
MANAGER = "user.slice/user-1000.slice/user@1000.service"

SYSTEMD_RUN = """import json, os, sys
from pathlib import Path
with open(os.environ["SYSTEMD_LOG"], "a", encoding="utf-8") as log:
    log.write(json.dumps(sys.argv[1:]) + "\\n")
command = sys.argv[sys.argv.index("--") + 1:]
if command == ["true"]:
    sys.exit(int(os.environ.get("SYSTEMD_PROBE_EXIT", "0")))
limit = next(item.split("=", 1)[1] for item in sys.argv if item.startswith("MemoryMax="))
self_cgroup, root = Path(os.environ["SYSTEMD_SELF_CGROUP"]), Path(os.environ["SYSTEMD_CGROUP_ROOT"])
relative = self_cgroup.read_text().strip()[len("0::/"):] if self_cgroup.exists() else ""
scope = (relative.rsplit("/", 1)[0] + "/" if "/" in relative else "") + "run-rerun.scope"
if not (root / scope).resolve().is_relative_to(root.resolve()):
    sys.exit(f"stand-in systemd-run: {scope} leaves the fixture cgroup root")
(root / scope).mkdir(parents=True, exist_ok=True)
if not os.environ.get("SYSTEMD_NO_CAP"):
    (root / scope / "memory.max").write_text(limit + "\\n")
    (root / scope / "memory.swap.max").write_text("0\\n")
(root / scope / "memory.events").write_text("oom 0\\noom_kill 0\\n")
self_cgroup.write_text("0::/" + scope + "\\n")
os.execv(command[0], command)
"""

SYSTEMCTL = """import json, os, sys
with open(os.environ["SYSTEMD_LOG"], "a", encoding="utf-8") as log:
    log.write(json.dumps(["systemctl", *sys.argv[1:]]) + "\\n")
print(os.environ.get("SYSTEMCTL_OOM", ""))
"""


@unittest.skipUnless(sys.platform == "linux", "the cgroup v2 cap is Linux's; Windows is not tested (16 Dec ruling)")
class FacadeMemoryCapTests(unittest.TestCase):
    def setUp(self):
        self.facade = FacadeRepository(self)
        self.facade.refresh_all("one")
        self.log = self.facade.scratch / "systemd.log"
        self.facade.environment.update(SYSTEMD_LOG=str(self.log), SYSTEMD_CGROUP_ROOT=str(self.facade.cgroup_root),
                                       SYSTEMD_SELF_CGROUP=str(self.facade.scratch / "self-cgroup"))
        self.facade.self_cgroup = self.facade.scratch / "self-cgroup"

    def tool(self, name, text):
        path = self.facade.bin / name
        path.write_text(f"#!{sys.executable}\n{text}", encoding="utf-8")
        path.chmod(0o755)

    def systemd(self, oom_policy="stop"):
        self.tool("systemd-run", SYSTEMD_RUN)
        self.tool("systemctl", SYSTEMCTL)
        self.facade.environment["SYSTEMCTL_OOM"] = oom_policy

    def place(self, leaf, limits=None):
        """Put the facade's process in `leaf`; `limits` maps an ancestor path to (memory.max, swap)."""
        self.facade.self_cgroup.write_text(f"0::/{leaf}\n")
        (self.facade.cgroup_root / leaf).mkdir(parents=True, exist_ok=True)
        for path, (memory, swap) in (limits or {}).items():
            folder = self.facade.cgroup_root / path
            folder.mkdir(parents=True, exist_ok=True)
            (folder / "memory.max").write_text(f"{memory}\n")
            (folder / "memory.swap.max").write_text(f"{swap}\n")
            (folder / "memory.events").write_text("oom 0\noom_kill 0\n")

    def calls(self):
        return [json.loads(line) for line in self.log.read_text().splitlines()] if self.log.exists() else []

    def wraps(self):
        return [call for call in self.calls() if call[0] != "systemctl"]

    def test_a_memory_max_above_the_default_or_malformed_stops_before_any_child(self):
        """Job: contract: coverage-tools-running.md Memory cap, DYDO_MEMORY_MAX may only lower the 8G cap; a higher or malformed value exits 2 before any child runs"""
        for value, raised in (("9G", True), ("8193M", True), ("lots", False), ("0", False), ("-1G", False), ("8GB", False), ("", False)):
            with self.subTest(value=value):
                self.facade.environment["DYDO_MEMORY_MAX"] = value

                outcome = self.facade.run("all")

                self.assertEqual(2, outcome.code, outcome)
                self.assertEqual(raised, "a cap hit is a finding; raising the cap is not allowed" in outcome.stderr)
                self.assertEqual([], self.facade.launches())
                self.assertEqual([], self.facade.results())

    def test_without_systemd_run_the_operation_runs_uncapped_and_says_so_once(self):
        """Job: contract: coverage-tools-running.md Memory cap, no systemd-run on PATH is unavailable: one warning line, limit null, and the rows still run"""
        outcome = self.facade.run("all")

        self.assertEqual(0, outcome.code, outcome)
        warnings = [line for line in outcome.stderr.splitlines() if line.startswith("memory cap unavailable: ")]
        self.assertEqual(1, len(warnings), outcome)
        cap = outcome.result["memoryCap"]
        self.assertEqual(("unavailable", None, "exact"), (cap["state"], cap["limit"], cap["memoryCapHitReporting"]))
        self.assertEqual(["one-test"], [launch["label"] for launch in self.facade.launches()])

    def test_the_operation_reruns_once_in_a_capped_scope_of_the_callers_slice(self):
        """Job: contract: coverage-tools-running.md Memory cap, enforced: probe, then one rerun under systemd-run with the exact scope properties, at the lower of the target and the tightest ancestor, in the caller's nearest slice"""
        cases = [({f"{MANAGER}/app.slice": ("max", "max")}, None, "8G", 8 * GIB, "app-agents.slice"),
                 ({f"{MANAGER}/app.slice": (4 * GIB, "max")}, None, "8G", 4 * GIB, "app-agents.slice"),
                 ({}, "256M", "256M", 256 * 1024 ** 2, "app-agents.slice"),
                 ({}, "1.5G", "1.5G", int(1.5 * GIB), "app-agents.slice"),
                 ({}, "1048576", "1048576", 1048576, "app-agents.slice")]
        for limits, requested, _, limit, slice_name in cases:
            with self.subTest(limits=limits, requested=requested):
                self.log.unlink(missing_ok=True)
                self.facade.log.unlink(missing_ok=True)
                self.systemd()
                self.place(f"{MANAGER}/app.slice/{slice_name}/caller.scope", limits)
                self.facade.environment.pop("DYDO_MEMORY_MAX", None)
                if requested:
                    self.facade.environment["DYDO_MEMORY_MAX"] = requested

                outcome = self.facade.run("test", "--stack", "one", "--", "$(touch pwned)", "a b")

                self.assertEqual(0, outcome.code, outcome)
                prefix = ["--user", "--scope", f"--slice={slice_name}", "--quiet", "-p", f"MemoryMax={limit}", "-p",
                          "MemorySwapMax=0", "-p", "OOMPolicy=continue", "--expand-environment=no", "--"]
                probe, rerun = self.wraps()
                self.assertEqual([*prefix, "true"], probe)
                self.assertEqual(prefix, rerun[:len(prefix)])
                self.assertEqual(["$(touch pwned)", "a b"], rerun[-2:])
                self.assertEqual(["$(touch pwned)", "a b"], self.facade.launches()[0]["argv"])
                self.assertFalse((self.facade.repo / "pwned").exists())
                cap = outcome.result["memoryCap"]
                self.assertEqual(("enforced", limit), (cap["state"], cap["limit"]))
                self.assertIn(slice_name, cap["reason"])

    def test_a_caller_in_app_slice_or_outside_a_user_manager_keeps_the_default_placement(self):
        """Job: contract: coverage-tools-running.md Memory cap, a caller directly in app.slice, or without a user-manager slice, gets no --slice option"""
        for leaf in (f"{MANAGER}/app.slice/caller.scope", "system.slice/runner.service", "caller.scope"):
            with self.subTest(leaf=leaf):
                self.log.unlink(missing_ok=True)
                self.systemd()
                self.place(leaf)

                outcome = self.facade.run("all")

                self.assertEqual(0, outcome.code, outcome)
                self.assertTrue(self.wraps())
                self.assertFalse([item for call in self.wraps() for item in call if item.startswith("--slice")])

    def test_a_cap_the_operation_cannot_establish_is_recorded_unavailable(self):
        """Job: contract: coverage-tools-running.md Memory cap, a failed probe or a rerun whose scope shows no cap runs uncapped with one warning"""
        for variable in ("SYSTEMD_PROBE_EXIT", "SYSTEMD_NO_CAP"):
            with self.subTest(variable=variable):
                self.log.unlink(missing_ok=True)
                self.facade.environment.pop("SYSTEMD_PROBE_EXIT", None)
                self.facade.environment.pop("SYSTEMD_NO_CAP", None)
                self.facade.environment[variable] = "1"
                self.systemd()
                self.place(f"{MANAGER}/app.slice/app-agents.slice/caller.scope")

                outcome = self.facade.run("all")

                self.assertEqual(0, outcome.code, outcome)
                self.assertEqual(("unavailable", None), (outcome.result["memoryCap"]["state"], outcome.result["memoryCap"]["limit"]))
                self.assertEqual(1, sum(line.startswith("memory cap unavailable: ") for line in outcome.stderr.splitlines()), outcome)
                self.assertEqual(1 if variable == "SYSTEMD_PROBE_EXIT" else 2, len(self.wraps()))

    def test_an_outer_scope_that_already_caps_the_run_is_inherited(self):
        """Job: contract: coverage-tools-running.md Memory cap, inherited only when the tightest ancestor is at or below the target with swap 0 and OOMPolicy=continue; otherwise enforced"""
        scope = f"{MANAGER}/app.slice/app-agents.slice/outer.scope"
        cases = [((4 * GIB, 0), "continue", "inherited"), ((8 * GIB, 0), "continue", "inherited"),
                 ((4 * GIB, "max"), "continue", "enforced"), ((4 * GIB, 0), "stop", "enforced"),
                 ((4 * GIB, 0), "", "enforced"), ((16 * GIB, 0), "continue", "enforced")]
        for (memory, swap), policy, state in cases:
            with self.subTest(memory=memory, swap=swap, policy=policy):
                self.log.unlink(missing_ok=True)
                self.systemd(policy)
                self.place(f"{scope}/caller", {scope: (memory, swap)})

                outcome = self.facade.run("all")

                self.assertEqual(0, outcome.code, outcome)
                self.assertEqual(state, outcome.result["memoryCap"]["state"])
                self.assertEqual(state == "enforced", bool(self.wraps()))
                if state == "inherited":
                    self.assertEqual(memory, outcome.result["memoryCap"]["limit"])
                    self.assertIn(["systemctl", "--user", "show", "-p", "OOMPolicy", "--value", "outer.scope"], self.calls())

    def test_help_and_capabilities_take_no_cap(self):
        """Job: contract: coverage-tools-running.md Memory cap, --help and capabilities run no children and take no cap"""
        self.systemd()
        self.place(f"{MANAGER}/app.slice/app-agents.slice/caller.scope")
        for arguments in (("--help",), ("capabilities",)):
            with self.subTest(arguments=arguments):
                outcome = self.facade.run(*arguments)

                self.assertEqual(0, outcome.code, outcome)
                self.assertEqual([], self.calls())
                self.assertNotIn("memory cap", outcome.stderr)

    def test_an_oom_kill_during_a_row_fails_it_as_a_cap_hit_whatever_the_child_returned(self):
        """Job: contract: coverage-tools-running.md Memory cap, a rise in oom_kill during a row fails it with exit 1, memoryCapHit and the finding text, also on stderr"""
        scope = f"{MANAGER}/app.slice/app-agents.slice/outer.scope"
        self.systemd("continue")
        self.place(f"{scope}/caller", {scope: (4 * GIB, 0)})
        self.facade.environment["CHILD_ONE-STATIC_OOM"] = str(self.facade.cgroup_root / scope / "memory.events")
        finding = ("memory cap hit (configured scope limit MemoryMax=4G; an enclosing slice budget may have "
                   "triggered the kill): a finding; do not raise the cap")

        outcome = self.facade.run("gate", "static")

        self.assertEqual(1, outcome.code, outcome)
        row = outcome.result["results"][0]
        self.assertEqual(("failed", 1, 0, True, finding), (row["state"], row["resultExit"], row["childExit"], row["memoryCapHit"], row["reason"]))
        self.assertEqual("exact", row["memoryCapHitReporting"])
        self.assertIn(finding, outcome.stderr)

    def test_a_test_row_derived_from_a_cap_hit_coverage_row_fails_the_same_way(self):
        """Job: contract: coverage-tools-running.md Memory cap, a test row derived from a cap-hit coverage row fails the same way"""
        scope = f"{MANAGER}/app.slice/app-agents.slice/outer.scope"
        self.systemd("continue")
        self.place(f"{scope}/caller", {scope: (4 * GIB, 0)})
        coverage = FacadeRepository.row("one-coverage")
        coverage["suiteVerdict"] = {"exit": ["suite", "exit"], "failure": ["findings", {"gate": "functional"}]}
        self.facade.manifest({"schema": 1, "artifactRoot": "results", "stacks": [self.facade.stack("one", coverage=coverage)]})
        self.facade.actions("one-coverage", {"path": self.facade.repo / "results/adapters/one-coverage.json",
                                             "text": json.dumps({"suite": {"exit": 0}, "findings": []})})
        self.facade.environment["CHILD_ONE-COVERAGE_OOM"] = str(self.facade.cgroup_root / scope / "memory.events")

        outcome = self.facade.run("--force-run")

        rows = {row["capability"]: row for row in outcome.result["results"]}
        self.assertEqual(1, outcome.code, outcome)
        self.assertEqual(("failed", True), (rows["test"]["state"], rows["test"]["memoryCapHit"]))
        self.assertIn("memory cap hit", rows["test"]["reason"])
        self.assertEqual([], rows["test"]["argv"])


if __name__ == "__main__":
    unittest.main()
