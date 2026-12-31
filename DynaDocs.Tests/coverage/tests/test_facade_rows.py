"""Testing facade rows, driven at the command line with stand-in adapters."""
import os
from pathlib import Path
import signal
import sys
import time
import unittest

from facade_fixture import FacadeRepository, alive


class FacadeRowTests(unittest.TestCase):
    def setUp(self):
        self.facade = FacadeRepository(self)
        self.alpha = self.facade.stack("alpha")
        self.facade.manifest({"schema": 1, "artifactRoot": "results", "stacks": [self.alpha]})

    def use(self, *stacks):
        self.facade.manifest({"schema": 1, "artifactRoot": "results", "stacks": list(stacks)})

    def test_row_state_follows_the_child_exit_and_capability(self):
        """Job: contract: coverage-tools-results.md Row states, a test row fails on any nonzero exit; a gate row is invalid on 2, interrupted on 130 and failed on any other nonzero exit"""
        cases = [("test", "0", "passed", 0), ("test", "1", "failed", 1), ("test", "2", "failed", 1),
                 ("test", "130", "failed", 1), ("static", "0", "passed", 0), ("static", "1", "failed", 1),
                 ("static", "5", "failed", 1), ("static", "2", "invalid", 2), ("static", "130", "interrupted", 130)]
        for capability, code, state, result_exit in cases:
            with self.subTest(capability=capability, child=code):
                self.facade.refresh("alpha-static")
                self.facade.mode(f"alpha-{capability}", f"exit:{code}")
                operation = ("test", "--stack", "alpha") if capability == "test" else ("gate", "static")

                outcome = self.facade.run(*operation)

                row = outcome.result["results"][0]
                self.assertEqual((state, int(code), result_exit), (row["state"], row["childExit"], row["resultExit"]), outcome)
                self.assertEqual(result_exit, outcome.code)

    def test_gate_exit_130_stops_dispatch_without_a_report(self):
        """Job: trap: DYD-5429 a missing report hid a gate interruption and the next adapter ran"""
        self.use(self.alpha, self.facade.stack("beta"))
        self.facade.mode("alpha-static", "exit:130")

        outcome = self.facade.run("gate", "static")

        self.assertEqual(130, outcome.code, outcome)
        self.assertEqual([("alpha", "static", "interrupted", 130)], outcome.rows())
        self.assertEqual(130, outcome.result["results"][0]["childExit"])
        self.assertEqual(["alpha-static"], [row["label"] for row in self.facade.launches()])

    def test_an_unavailable_capability_is_a_failed_closed_row_with_its_reason(self):
        """Job: contract: coverage-tools-results.md Row states, a capability the manifest declares unavailable is unavailable, exit 2, with its reason"""
        outcome = self.facade.run("gate", "mutation", "--since", "HEAD")

        self.assertEqual(2, outcome.code, outcome)
        row = outcome.result["results"][0]
        self.assertEqual(("unavailable", 2, "no mutation tool here", None), (row["state"], row["resultExit"], row["reason"], row["childExit"]))
        self.assertEqual([], self.facade.launches())

    def test_a_required_artifact_must_be_created_or_refreshed_by_the_child(self):
        """Job: contract: coverage-tools-results.md Row states, an unrefreshed required artifact is invalid, and the facade never deletes old evidence to manufacture freshness"""
        old = self.facade.repo / "results/adapters/alpha-static.json"
        old.parent.mkdir(parents=True)
        old.write_text("yesterday's report")

        stat = old.stat()

        stale = self.facade.run("gate", "static")

        self.assertEqual(("invalid", 2, 0), (stale.result["results"][0]["state"], stale.code, stale.result["results"][0]["childExit"]))
        self.assertIn("results/adapters/alpha-static.json", stale.result["results"][0]["reason"])
        self.assertEqual("yesterday's report", old.read_text(), "the facade touched the old evidence")
        self.assertEqual((stat.st_ino, stat.st_mtime_ns), (old.stat().st_ino, old.stat().st_mtime_ns))
        self.facade.refresh("alpha-static")

        fresh = self.facade.run("gate", "static")

        self.assertEqual(("passed", 0), (fresh.result["results"][0]["state"], fresh.code), fresh)

    def test_a_change_of_content_alone_or_of_metadata_alone_is_a_refresh(self):
        """Job: contract: testing-facade.md Manifest and adaptation, the facade compares file metadata and content, so new content under unchanged times, or a touch alone, refreshes the artifact"""
        old = self.facade.repo / "results/adapters/alpha-static.json"
        old.parent.mkdir(parents=True)
        cases = {"content, same size and times": ({"path": old, "text": "YESTERDAY'S REPORT", "keep_times": True}, True),
                 "metadata alone": ({"path": old, "touch": True}, False)}
        for name, (action, same_metadata) in cases.items():
            with self.subTest(name):
                old.write_text("yesterday's report")
                os.utime(old, ns=(10 ** 18, 10 ** 18))
                before = old.stat()
                self.facade.actions("alpha-static", action)

                outcome = self.facade.run("gate", "static")

                self.assertEqual("passed", outcome.result["results"][0]["state"], outcome)
                after = old.stat()
                if same_metadata:
                    # Only the bytes differ: the size, inode and times the facade also compares are unchanged.
                    self.assertEqual((before.st_size, before.st_ino, before.st_mtime_ns),
                                     (after.st_size, after.st_ino, after.st_mtime_ns))
                    self.assertEqual("YESTERDAY'S REPORT", old.read_text())
                else:
                    self.assertEqual("yesterday's report", old.read_text())

    def test_every_required_artifact_must_be_refreshed(self):
        """Job: contract: coverage-tools-results.md Row states, a configured gate row must create or refresh every required artifact; one left missing is invalid"""
        static = FacadeRepository.row("alpha-static")
        static["artifacts"].append({"path": "results/adapters/second.json", "required": True})
        self.use(self.facade.stack("alpha", static=static))
        self.facade.refresh("alpha-static")

        outcome = self.facade.run("gate", "static")

        row = outcome.result["results"][0]
        self.assertEqual(("invalid", 2), (row["state"], outcome.code), outcome)
        self.assertIn("results/adapters/second.json", row["reason"])

    def test_a_directory_artifact_is_compared_recursively(self):
        """Job: contract: testing-facade.md Manifest and adaptation, a directory artifact counts as refreshed only when an entry inside it changed"""
        folder = self.facade.repo / "results/report"
        (folder / "nested").mkdir(parents=True)
        (folder / "nested/data.json").write_text("old")
        static = {"state": "configured", "command": {"kind": "current-python", "argv": ["tools/child.py", "alpha-static"]},
                  "artifacts": [{"path": "results/report", "required": True}]}
        self.use(self.facade.stack("alpha", static=static))

        unchanged = self.facade.run("gate", "static")
        self.facade.actions("alpha-static", {"path": folder / "nested/data.json", "text": "new", "keep_times": True})
        changed = self.facade.run("gate", "static")

        self.assertEqual("invalid", unchanged.result["results"][0]["state"], unchanged)
        self.assertEqual("passed", changed.result["results"][0]["state"], changed)

    def test_the_aggregate_is_the_highest_priority_row_exit(self):
        """Job: contract: testing-facade.md Stable grammar, the aggregate prefers interruption, then unavailable or invalid work, then measured failure, then pass"""
        beta, gamma = self.facade.stack("beta"), self.facade.stack("gamma")
        cases = [(("exit:0", "exit:0", "exit:0"), 0), (("exit:1", "exit:0", "exit:0"), 1),
                 (("exit:1", "exit:2", "exit:0"), 2), (("exit:2", "exit:1", "exit:130"), 130)]
        self.use(self.alpha, beta, gamma)
        for modes, aggregate in cases:
            with self.subTest(modes=modes):
                for name, mode in zip(("alpha", "beta", "gamma"), modes):
                    self.facade.refresh(f"{name}-static")
                    self.facade.mode(f"{name}-static", mode)

                outcome = self.facade.run("gate", "static")

                self.assertEqual(aggregate, outcome.code, outcome)
                self.assertEqual(aggregate, outcome.result["aggregateExit"])
                self.assertIn(f"Aggregate: {aggregate}", outcome.stdout.splitlines())

    def test_a_row_local_defect_skips_only_that_row(self):
        """Job: contract: testing-facade.md Manifest and adaptation, a malformed row is invalid while its valid peers still run before the aggregate is reported"""
        defects = {"reason on a configured row": {**FacadeRepository.row("beta-static"), "reason": "x"},
                   "an angle placeholder": FacadeRepository.row("beta-static", extra=("<path>",)),
                   "a missing executable": {"state": "configured", "command": {"kind": "argv", "argv": ["no-such-tool"]},
                                            "artifacts": [{"path": "results/x.json", "required": True}]},
                   "no required artifact": FacadeRepository.row("beta-static", artifact=False),
                   "an escaping artifact": {**FacadeRepository.row("beta-static"), "artifacts": [{"path": "../x.json", "required": True}]},
                   "a base outside mutation": FacadeRepository.row("beta-static", extra=("{base}",)),
                   "an unavailable row with a command": {"state": "unavailable", "reason": "r", "command": {"kind": "argv", "argv": ["x"]}}}
        for name, broken in defects.items():
            with self.subTest(name):
                self.facade.log.unlink(missing_ok=True)
                self.facade.refresh("alpha-static")
                self.use(self.alpha, self.facade.stack("beta", static=broken))

                outcome = self.facade.run("gate", "static")

                self.assertEqual(2, outcome.code, outcome)
                self.assertEqual([("alpha", "static", "passed", 0), ("beta", "static", "invalid", 2)], outcome.rows())
                self.assertEqual(["alpha-static"], [launch["label"] for launch in self.facade.launches()])

    def test_isolation_is_a_claim_the_manifest_must_evidence(self):
        """Job: contract: testing-facade.md Manifest and adaptation, worktree isolation names a verified adapter; unavailable evidence makes the row unavailable"""
        (self.facade.repo / "tools/adapter.py").write_text("")
        verified = {"requirement": "git-worktree-copy-working-changes", "evidence": {"state": "verified", "kind": "adapter", "path": "tools/adapter.py"}}
        missing = {"requirement": "git-worktree-copy-working-changes", "evidence": {"state": "verified", "kind": "adapter", "path": "tools/none.py"}}
        unavailable = {"requirement": "per-run-artifacts", "evidence": {"state": "unavailable", "reason": "no adapter yet"}}
        for isolation, state in ((verified, "passed"), (missing, "invalid"), (unavailable, "unavailable")):
            with self.subTest(isolation=isolation["evidence"]):
                self.use(self.facade.stack("alpha", isolation=isolation))

                outcome = self.facade.run("all")

                self.assertEqual(state, outcome.result["results"][0]["state"], outcome)
                self.assertEqual(isolation, outcome.result["results"][0]["isolation"])

    def test_an_argv_executable_resolves_from_the_stack_working_directory(self):
        """Job: contract: coverage-tools-running.md Operations, an executable path resolves from the stack's cwd without changing the recorded vector; a bare name uses the platform search"""
        (self.facade.repo / "sub").mkdir()
        tool = self.facade.repo / "sub/tool"
        tool.write_text(f"#!{sys.executable}\nimport os, sys; open(os.environ['PROBE'], 'w').write(os.getcwd())\n")
        tool.chmod(0o755)
        os.symlink(tool, self.facade.bin / "bare-tool")
        for index, argv in enumerate((["./tool"], ["bare-tool"])):
            with self.subTest(argv=argv):
                probe = self.facade.scratch / f"probe-{index}"
                self.facade.environment["PROBE"] = str(probe)
                test = {"state": "configured", "command": {"kind": "argv", "argv": argv}, "artifacts": []}
                self.use(self.facade.stack("alpha", cwd="sub", test=test))

                outcome = self.facade.run("all")

                self.assertEqual(0, outcome.code, outcome)
                self.assertEqual(argv, outcome.result["results"][0]["argv"])
                self.assertEqual((self.facade.repo / "sub").resolve(), Path(probe.read_text()).resolve())

    @unittest.skipIf(sys.platform == "win32", "the build-server defaults are read here off Windows; Windows is not tested (16 Dec ruling)")
    def test_children_get_the_row_deadline_python_and_build_server_defaults(self):
        """Job: contract: coverage-tools-running.md Operations and Memory cap, the facade exports DYDO_ROW_DEADLINE and PYTHON and sets the three build-server defaults only where the caller left them unset"""
        caller = {"MSBUILDDISABLENODEREUSE": "", "UseSharedCompilation": "true"}
        self.facade.environment.update(caller)

        outcome = self.facade.run("all")

        self.assertEqual(0, outcome.code, outcome)
        seen = self.facade.launches()[0]["env"]
        self.assertEqual(sys.executable, seen["PYTHON"])
        self.assertIsNotNone(seen["DYDO_ROW_DEADLINE"])
        self.assertEqual({"MSBUILDDISABLENODEREUSE": "", "UseSharedCompilation": "true", "DOTNET_CLI_USE_MSBUILD_SERVER": "0"},
                         {key: seen[key] for key in ("MSBUILDDISABLENODEREUSE", "UseSharedCompilation", "DOTNET_CLI_USE_MSBUILD_SERVER")})
        del self.facade.environment["MSBUILDDISABLENODEREUSE"], self.facade.environment["UseSharedCompilation"]
        self.facade.log.unlink()

        self.facade.run("all")

        seen = self.facade.launches()[0]["env"]
        self.assertEqual(("1", "false"), (seen["MSBUILDDISABLENODEREUSE"], seen["UseSharedCompilation"]))

    def test_each_row_gets_a_fresh_1800_second_deadline_plus_30_of_cleanup(self):
        """Job: contract: coverage-tools-running.md Operations, every row's exported deadline is 1800 s of execution plus 30 s of cleanup from its own dispatch"""
        self.use(self.alpha, self.facade.stack("beta"))
        self.facade.refresh_all("alpha", "beta")
        self.facade.mode("alpha-test", "sleep:3")
        before = time.monotonic()

        outcome = self.facade.run("--force-run")

        self.assertEqual(0, outcome.code, outcome)
        launches, ends = self.facade.launches(), self.facade.ends()
        self.assertEqual(6, len(launches))
        # Each row is dispatched after the previous child ended (or after the facade started) and
        # before its own child starts, so its deadline lies 1830 s after a point in that interval.
        lower = before
        for launch in launches:
            with self.subTest(row=launch["label"]):
                self.assertGreaterEqual(launch["deadline"], lower + 1830 - 0.001)
                self.assertLessEqual(launch["deadline"], launch["start"] + 1830)
            lower = ends[launch["label"]]

    def test_a_hung_row_is_stopped_and_no_later_row_is_dispatched(self):
        """Job: trap: DYD-1157, a hung adapter's whole process group is stopped at its row deadline after the cleanup window, and every later row stays undispatched"""
        self.use(self.alpha, self.facade.stack("beta"))
        self.facade.refresh_all("alpha", "beta")
        for capability, label in (("static", "alpha-static"), ("test", "alpha-test")):
            with self.subTest(capability=capability):
                self.facade.log.unlink(missing_ok=True)
                self.facade.mode(label, "ignore")
                self.facade.environment[f"CHILD_{label.upper()}_MEMBER"] = "1"
                operation = ("gate", "static") if capability == "static" else ("all",)

                outcome = self.facade.run(*operation, factor=1000, timeout=60)

                member = int((self.facade.scratch / f"{label}.member.pid").read_text())
                adapter = self.facade.launches()[0]["pid"]
                self.assertEqual((False, False), (alive(adapter), alive(member)), "the hung adapter's group outlived its row")
                self.assertEqual(130, outcome.code, outcome)
                row = outcome.result["results"][0]
                self.assertEqual("interrupted", row["state"])
                self.assertIn("row deadline exceeded after adapter cleanup", row["reason"])
                self.assertEqual([label], [launch["label"] for launch in self.facade.launches()])
                self.assertEqual(1, len(outcome.result["results"]))
                self.facade.mode(label, "exit:0")
                del self.facade.environment[f"CHILD_{label.upper()}_MEMBER"]

    @unittest.skipIf(sys.platform == "win32", "SIGINT delivery to the facade; Windows is not tested (16 Dec ruling)")
    def test_an_interrupt_lets_the_adapter_clean_up_and_stops_every_later_row(self):
        """Job: contract: coverage-tools-results.md Row states, an interrupt reaches the adapter's process group, which gets its cleanup window; the raw exit is kept, later rows stop and the aggregate is 130"""
        self.use(self.alpha, self.facade.stack("beta"))
        self.facade.refresh_all("alpha", "beta")
        self.facade.mode("alpha-static", "cleanup:1")
        self.facade.environment["CHILD_ALPHA-STATIC_MEMBER"] = "1"
        process = self.facade.run("gate", "static", wait=False)
        self.facade.await_file(self.facade.scratch / "alpha-static.started")

        os.kill(process.pid, signal.SIGINT)
        outcome = self.facade.finish(process)

        self.assertEqual("cleaned", (self.facade.scratch / "alpha-static.member.cleaned").read_text(),
                         "the interrupt did not reach the second member of the adapter's group")
        self.assertEqual(130, outcome.code, outcome)
        self.assertEqual("cleaned", (self.facade.scratch / "alpha-static.cleaned").read_text())
        rows = outcome.result["results"]
        self.assertEqual([("alpha", "static", "interrupted", 130), ("beta", "static", "interrupted", 130)], outcome.rows())
        self.assertEqual(3, rows[0]["childExit"])
        self.assertEqual(["alpha-static"], [launch["label"] for launch in self.facade.launches()])
        self.assertEqual(130, outcome.result["aggregateExit"])

    @unittest.skipIf(sys.platform == "win32", "SIGINT delivery to the facade; Windows is not tested (16 Dec ruling)")
    def test_an_adapter_that_ignores_the_interrupt_is_ended_after_the_cleanup_window(self):
        """Job: contract: testing-facade.md Manifest and adaptation, the facade grants the adapter's cleanup window, then escalates on its whole process group and records 130"""
        self.facade.refresh("alpha-static")
        self.facade.mode("alpha-static", "ignore")
        self.facade.environment["CHILD_ALPHA-STATIC_MEMBER"] = "1"
        process = self.facade.run("gate", "static", factor=1000, wait=False)
        self.facade.await_file(self.facade.scratch / "alpha-static.started")

        os.kill(process.pid, signal.SIGINT)
        outcome = self.facade.finish(process, timeout=60)

        member = int((self.facade.scratch / "alpha-static.member.pid").read_text())
        self.assertEqual((False, False), (alive(self.facade.launches()[0]["pid"]), alive(member)),
                         "a member of the adapter's group outlived the escalation")
        self.assertEqual(130, outcome.code, outcome)
        self.assertEqual("interrupted", outcome.result["results"][0]["state"])


if __name__ == "__main__":
    unittest.main()
