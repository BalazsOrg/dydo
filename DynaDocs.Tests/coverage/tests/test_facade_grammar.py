"""The testing facade's command grammar and its result record, driven at its command line.

Spec: dydo/guides/testing-facade.md (Stable grammar, Manifest and adaptation) and
dydo/reference/coverage-tools-running.md (Operations). Every expected value is the spec's."""
import json
import re
import subprocess
import unittest

from facade_fixture import FacadeRepository, git

ALIAS_NOTICE = ("gate coverage is a deprecated alias of report coverage through 4.0.0; "
                "use report coverage")


class FacadeGrammarTests(unittest.TestCase):
    def setUp(self):
        self.facade = FacadeRepository(self)
        self.two = [self.facade.stack("alpha"), self.facade.stack("beta")]
        self.facade.manifest({"schema": 1, "artifactRoot": "results", "stacks": self.two})
        self.facade.refresh_all("alpha", "beta")

    def labels(self):
        return [launch["label"] for launch in self.facade.launches()]

    def test_bare_and_help_invocations_create_no_result(self):
        """Job: contract: testing-facade.md Stable grammar, bare invocation prints help and exits 2; --help exits 0; neither creates a result"""
        for arguments, code in (((), 2), (("--help",), 0)):
            with self.subTest(arguments=arguments):
                outcome = self.facade.run(*arguments)

                self.assertEqual(code, outcome.code, outcome)
                self.assertIn("Usage", outcome.stdout)
                self.assertEqual([], self.facade.results())
                self.assertEqual([], self.labels())

    def test_each_operation_runs_exactly_its_capability_in_manifest_order(self):
        """Job: contract: coverage-tools-running.md Operations, all runs test rows only; gate and report run exactly the named capability for every stack in manifest order"""
        cases = [(("all",), "all", ["alpha-test", "beta-test"]),
                 (("all", "--stack", "beta,alpha"), "all", ["alpha-test", "beta-test"]),
                 (("gate", "static"), "gate static", ["alpha-static", "beta-static"]),
                 (("report", "coverage", "--stack", "beta"), "report coverage", ["beta-coverage"]),
                 (("test", "--stack", "beta"), "test", ["beta-test"])]
        for arguments, name, launched in cases:
            with self.subTest(arguments=arguments):
                self.facade.log.unlink(missing_ok=True)

                outcome = self.facade.run(*arguments)

                self.assertEqual(0, outcome.code, outcome)
                self.assertEqual(launched, self.labels())
                self.assertEqual(name, outcome.result["operation"]["name"])
                self.assertEqual(sorted({label.split("-")[0] for label in launched}), sorted(outcome.result["selectedStacks"]))

    def test_test_forwards_the_arguments_after_the_separator_as_literal_argv(self):
        """Job: contract: testing-facade.md Stable grammar, test --stack NAME -- ARGS forwards each argument after -- as one literal argv item, without a shell"""
        forwarded = ["--filter", "Name~A B", "$(touch pwned)", "*", "a;b"]

        outcome = self.facade.run("test", "--stack", "alpha", "--", *forwarded)

        self.assertEqual(0, outcome.code, outcome)
        self.assertEqual(forwarded, self.facade.launches()[0]["argv"])
        self.assertFalse((self.facade.repo / "pwned").exists())
        self.assertEqual(forwarded, outcome.result["results"][0]["argv"][-len(forwarded):])

    def test_requests_the_grammar_refuses_start_nothing_and_exit_2(self):
        """Job: contract: testing-facade.md Stable grammar and Manifest and adaptation, a request error starts nothing; gate and report forward nothing and report coverage rejects narrowing"""
        refused = [("test",), ("test", "--stack", "alpha,beta"), ("test", "--stack", "gamma"),
                   ("gate", "static", "--", "--filter", "x"), ("report", "coverage", "--", "--filter", "x"),
                   ("gate", "mutation"), ("gate", "static", "--since", "HEAD"), ("gate", "test"),
                   ("report", "static"), ("launch",), ("all", "--stack", "")]
        for arguments in refused:
            with self.subTest(arguments=arguments):
                outcome = self.facade.run(*arguments)

                self.assertEqual(2, outcome.code, outcome)
                self.assertEqual([], self.labels())
                self.assertEqual([], self.facade.results())

    def test_gate_coverage_is_the_deprecated_alias_of_report_coverage(self):
        """Job: contract: coverage-tools-running.md Operations, gate coverage prints the deprecation notice to stderr, runs the same rows and records report coverage"""
        outcome = self.facade.run("gate", "coverage")

        self.assertEqual(0, outcome.code, outcome)
        self.assertIn(ALIAS_NOTICE, outcome.stderr.splitlines())
        self.assertEqual(["alpha-coverage", "beta-coverage"], self.labels())
        self.assertEqual("report coverage", outcome.result["operation"]["name"])

    def test_mutation_replaces_its_one_base_item_with_the_since_value(self):
        """Job: contract: testing-facade.md Manifest and adaptation, mutation has exactly one argv item equal to {base}, replaced by --since's value"""
        mutation = FacadeRepository.row("alpha-mutation", extra=("--since={base}", "{base}"))
        exact = FacadeRepository.row("alpha-mutation", extra=("{base}",))
        for config, code, argv in ((exact, 0, ["origin/main"]), (mutation, 2, None)):
            with self.subTest(argv=config["command"]["argv"]):
                self.facade.log.unlink(missing_ok=True)
                self.facade.manifest({"schema": 1, "artifactRoot": "results",
                                      "stacks": [self.facade.stack("alpha", mutation=config)]})
                self.facade.refresh("alpha-mutation")

                outcome = self.facade.run("gate", "mutation", "--since", "origin/main")

                self.assertEqual(code, outcome.code, outcome)
                self.assertEqual([argv] if argv else [], [launch["argv"] for launch in self.facade.launches()])
                self.assertEqual("origin/main", outcome.result["operation"]["since"])

    def test_force_run_selects_test_static_and_coverage_of_every_stack_never_mutation(self):
        """Job: contract: coverage-tools-running.md Operations, --force-run selects test, static and coverage for every stack and never mutation"""
        outcome = self.facade.run("--force-run")

        self.assertEqual(0, outcome.code, outcome)
        expected = [f"{stack}-{capability}" for stack in ("alpha", "beta") for capability in ("test", "static", "coverage")]
        self.assertEqual(expected, self.labels())
        self.assertEqual([(stack, capability) for stack in ("alpha", "beta") for capability in ("test", "static", "coverage")],
                         [row[:2] for row in outcome.rows()])

    def test_capabilities_inspects_without_running_children_or_writing_results(self):
        """Job: contract: testing-facade.md Stable grammar, capabilities checks every row without running children; valid with unavailable rows is 0, a malformed entry is reported beside valid peers and is 2"""
        broken = dict(self.two[1])
        broken["capabilities"] = {**broken["capabilities"], "static": {"state": "configured", "command": {"kind": "argv", "argv": []}, "artifacts": []}}
        for stacks, code in ((self.two, 0), ([self.two[0], broken], 2)):
            with self.subTest(code=code):
                self.facade.manifest({"schema": 1, "artifactRoot": "results", "stacks": stacks})

                outcome = self.facade.run("capabilities")

                self.assertEqual(code, outcome.code, outcome)
                self.assertRegex(outcome.stdout, r"(?m)^alpha:\n  test: configured\n  static: configured\n  coverage: configured\n  mutation: unavailable: no mutation tool here$")
                self.assertEqual(code == 2, bool(re.search(r"(?m)^  static: invalid", outcome.stdout)))
                self.assertEqual([], self.labels())
                self.assertFalse((self.facade.repo / "results").exists())
                self.assertNotIn("memory cap", outcome.stderr)

    def test_a_started_operation_writes_one_result_record_and_prints_its_path(self):
        """Job: contract: coverage-tools-running.md Operations and testing-facade.md Stable grammar, the result.json path, candidate, operation, stacks, ordered rows and aggregate exit"""
        (self.facade.repo / "untracked.txt").write_text("dirty")

        outcome = self.facade.run("gate", "static")

        self.assertEqual(0, outcome.code, outcome)
        paths = self.facade.results()
        self.assertEqual(1, len(paths))
        self.assertRegex(paths[0].parent.name, r"^run-\d{13}-[0-9a-f]{8}$")
        self.assertIn(f"Result: {paths[0]}", outcome.stdout.splitlines())
        record = outcome.result
        self.assertEqual(1, record["schema"])
        self.assertEqual({"commit": "unknown", "dirty": True}, record["candidate"])
        self.assertEqual({"name": "gate static"}, record["operation"])
        self.assertEqual(["alpha", "beta"], record["selectedStacks"])
        self.assertEqual(0, record["aggregateExit"])
        self.assertIn("state", record["memoryCap"])
        row = record["results"][0]
        for field in ("stack", "capability", "state", "argv", "cwd", "isolation", "childExit", "resultExit", "artifacts"):
            self.assertIn(field, row)
        self.assertEqual(("alpha", "static", "passed", 0, 0), (row["stack"], row["capability"], row["state"], row["childExit"], row["resultExit"]))

    def test_the_candidate_names_the_committed_head_and_a_clean_tree(self):
        """Job: contract: testing-facade.md Stable grammar, the result records the candidate commit and its dirty state"""
        (self.facade.repo / ".gitignore").write_text("results/\n")
        git(self.facade.repo, "add", ".", environment=self.facade.environment)
        git(self.facade.repo, "commit", "--quiet", "-m", "fixture", environment=self.facade.environment)
        head = subprocess.run(["git", "-C", str(self.facade.repo), "rev-parse", "HEAD"], capture_output=True,
                              text=True, check=True, env=self.facade.environment).stdout.strip()

        outcome = self.facade.run("all")

        self.assertEqual(0, outcome.code, outcome)
        self.assertEqual({"commit": head, "dirty": False}, outcome.result["candidate"])

    def test_untracked_inputs_count_even_when_git_hides_them(self):
        """Job: trap: DYD-5457 status.showUntrackedFiles hid an untracked test input from the receipt"""
        repo = self.facade.repo
        git(repo, "config", "--local", "status.showUntrackedFiles", "no", environment=self.facade.environment)
        (repo / ".gitignore").write_text("results/\n")
        git(repo, "add", ".", environment=self.facade.environment)
        git(repo, "commit", "--quiet", "-m", "fixture", environment=self.facade.environment)

        before = self.facade.run("test", "--stack", "alpha")
        (repo / "fixture.txt").write_text("extra input")
        after = self.facade.run("test", "--stack", "alpha")

        self.assertIs(before.result["candidate"]["dirty"], False, before)
        self.assertIs(after.result["candidate"]["dirty"], True, after)

    def test_a_failed_status_preserves_the_commit_but_cannot_claim_a_clean_tree(self):
        """Job: trap: DYD-4494 an unreadable Git index made a dirty tree look clean in result.json"""
        repo = self.facade.repo
        tracked = repo / "tracked.txt"
        tracked.write_text("before")
        git(repo, "add", ".", environment=self.facade.environment)
        git(repo, "commit", "--quiet", "-m", "fixture", environment=self.facade.environment)
        head = subprocess.run(["git", "rev-parse", "HEAD"], cwd=repo, capture_output=True, text=True,
                              check=True, env=self.facade.environment).stdout.strip()
        tracked.write_text("after")
        (repo / ".git/index").write_bytes(b"broken index")

        outcome = self.facade.run("all")

        self.assertEqual(0, outcome.code, outcome)
        self.assertEqual({"commit": head, "dirty": "unknown"}, outcome.result["candidate"])

    def test_a_manifest_or_destination_error_starts_nothing(self):
        """Job: contract: testing-facade.md Stable grammar and Manifest and adaptation, a global JSON, schema or destination error starts no adapter and exits 2"""
        (self.facade.repo / "occupied").write_text("a file, not a folder")
        broken = [("not json", None), ({"schema": 2, "artifactRoot": "results", "stacks": self.two}, None),
                  ({"schema": 1, "artifactRoot": "../outside", "stacks": self.two}, None),
                  ({"schema": 1, "artifactRoot": "occupied/results", "stacks": self.two}, None),
                  ({"schema": 1, "artifactRoot": "results", "stacks": [self.two[0], self.two[0]]}, None)]
        for manifest, _ in broken:
            with self.subTest(manifest=str(manifest)[:60]):
                path = self.facade.repo / "tools/code_check.json"
                path.write_text(manifest if isinstance(manifest, str) else json.dumps(manifest), encoding="utf-8")

                outcome = self.facade.run("all")

                self.assertEqual(2, outcome.code, outcome)
                self.assertEqual([], self.labels())
                self.assertFalse((self.facade.scratch / "outside").exists())


if __name__ == "__main__":
    unittest.main()
