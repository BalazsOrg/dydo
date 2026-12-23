namespace DynaDocs.Tests;

// The exact commands the 3.6.0 session retro found the guard misreading (DYD-406), copied byte for byte
// from their original transcripts: Claude's Bash or PowerShell tool input, or the cmd a Codex exec ran.
// GS-0N names the retro item each one reproduces.
public static partial class GuardRetroCommands
{
    // GS-01, Codex on Windows (PowerShell): a plan read through $p=Get-Content, then sliced.
    public const string Gs01SlicedRead = "$p=Get-Content dydo/project/plans/ripple-selection.md; $p[210..460]; Get-Content dydo/guides/working-tree-standard.md; Get-Content dydo/understand/about.md; Get-Content dydo/understand/architecture.md; $s=Get-Content dydo/reference/linear-workspace-standard.md; $n=($s|Select-String '^## Communication').LineNumber; $s[($n-1)..([Math]::Min($s.Length-1,$n+85))]; git rev-parse HEAD";

    // GS-01, Codex on Windows (PowerShell): a standard read through $lines=Get-Content, then Select-String and a slice.
    public const string Gs01SelectStringRead = "Get-Content dydo/understand/about.md; Get-Content dydo/understand/architecture.md; Get-Content dydo/guides/coding-standards.md; $lines=Get-Content dydo/reference/linear-workspace-standard.md; $start=($lines | Select-String '^## Communication and evidence').LineNumber; $lines[($start-1)..($lines.Length-1)]";

    // GS-03, Codex (PowerShell): an rg pattern whose alternation names cs2ts.
    public const string Gs03RgPattern = "git ls-files dydo/reference; Get-Content dydo/reference/agent-permissions.md | Select-Object -First 16; Get-Content dydo/reference/mutation-equivalence-registry.md | Select-Object -First 16; Get-Content dydo/reference/test-metadata.md | Select-Object -First 18; rg -n '(coverage-tools|test-metadata|mutation-testing|cs2ts|agent-permissions|tools\\.md)' --glob '!dydo/project/**' --glob '!archive/**' --glob '!architecture.checkpoints/**' --glob '!*.stackdump' --glob '!**/pnpm-lock.yaml' dydo/reference/_reference.md setup-skills.mjs tools skills .github dydo/guides | Select-Object -First 70; Get-Command dydo,python,node,gh | Select-Object Name,Source";

    // GS-04, Codex (PowerShell): Python test declarations whose bodies are pass, on python's stdin.
    public const string Gs04PreflightDeclarations =
        "@'\n" +
        "from pathlib import Path\n" +
        "p = Path('tools/ci_runner/tests/suite/test_agent_test_command.py')\n" +
        "p.write_text(p.read_text(encoding='utf-8') + '''\n" +
        "\n" +
        "# LC-1182 acceptance cases; bodies are filled with the implementation.\n" +
        "@QUALITY\n" +
        "def test_preflight_refuses_unreachable_docker_before_collection():\n" +
        "    pass\n" +
        "\n" +
        "\n" +
        "@QUALITY\n" +
        "def test_preflight_refuses_missing_browser_executables_before_collection():\n" +
        "    pass\n" +
        "\n" +
        "\n" +
        "@QUALITY\n" +
        "def test_preflight_checks_stack_harness_prerequisites_before_collection():\n" +
        "    pass\n" +
        "\n" +
        "\n" +
        "@QUALITY\n" +
        "def test_preflight_refuses_temp_inside_any_checkout_or_node_modules():\n" +
        "    pass\n" +
        "\n" +
        "\n" +
        "@QUALITY\n" +
        "def test_preflight_refuses_unwritable_temp_and_scratch():\n" +
        "    pass\n" +
        "\n" +
        "\n" +
        "@QUALITY\n" +
        "def test_preflight_refuses_low_space_temp_and_scratch():\n" +
        "    pass\n" +
        "\n" +
        "\n" +
        "@QUALITY\n" +
        "def test_preflight_checks_only_selected_routes_plus_ripple():\n" +
        "    pass\n" +
        "\n" +
        "\n" +
        "@QUALITY\n" +
        "def test_preflight_passes_run_and_plan_without_repairing_the_host():\n" +
        "    pass\n" +
        "''', encoding='utf-8')\n" +
        "'@ | python -";

    // GS-04, Codex (PowerShell): pre-edit evidence and Python declarations whose bodies are pass, on python's stdin.
    public const string Gs04LightLanesDeclarations =
        "@'\n" +
        "from pathlib import Path\n" +
        "import json, subprocess, datetime\n" +
        "root=Path.cwd(); scratch=root/'dydo/agents/workspace/lc-1184'; scratch.mkdir(parents=True,exist_ok=True)\n" +
        "def git(*args): return subprocess.check_output(['git',*args],text=True).strip()\n" +
        "assert git('branch','--show-current')=='LC-1184-balanced-tools-light'\n" +
        "assert Path(git('rev-parse','--show-toplevel')).resolve()==root.resolve()\n" +
        "subprocess.run(['git','merge-base','--is-ancestor','027b634593ab28cd92d56ccee0fbf3546c0a5ecb','HEAD'],check=True)\n" +
        "assert not git('status','--porcelain')\n" +
        "owned=['tools/test.py','tools/ci_runner/light_lanes.py','tools/ci_runner/ripple.py','tools/ci_runner/pytest_adapter.py','tools/ci_runner/tests/suite/test_agent_test_command.py','tools/ci_runner/tests/suite/test_ci_ripple.py','tools/ci_runner/tests/suite/test_ci_pytest_adapter.py','tools/ci_runner/tests/suite_ts/test_vitest_adapter.py','tools/ci_runner/tests/suite_ts/fixtures/vitest.sample.config.mjs','tools/ci_runner/tests/suite_ts/fixtures/vitest.import-cause.config.mjs','tools/coverage/tests/fixtures/vitest_worker_crash/vitest.config.mjs','tools/coverage/tests/test_vitest_worker_crash.py','dydo/guides/testing-strategy.md']\n" +
        "(scratch/'pre-edit.json').write_text(json.dumps({'at':datetime.datetime.now(datetime.timezone.utc).isoformat(),'branch':git('branch','--show-current'),'root':str(root),'head':git('rev-parse','HEAD'),'base_ancestor':True,'clean':True,'owned_paths':owned,'merges':git('log','-2','--format=%H %P %s').splitlines()},indent=2))\n" +
        "p=root/owned[4]\n" +
        "with p.open('a',encoding='utf-8',newline='\\n') as f:\n" +
        " f.write('''\n" +
        "\n" +
        "# LC-1184 acceptance cases: authored before the implementation.\n" +
        "@QUALITY\n" +
        "def test_light_lanes_balance_fallback_weights_and_manifest_ties():\n" +
        "    pass\n" +
        "\n" +
        "\n" +
        "@QUALITY\n" +
        "def test_light_lanes_unknown_global_and_transitive_resources_are_safe():\n" +
        "    pass\n" +
        "\n" +
        "\n" +
        "@QUALITY\n" +
        "def test_light_lanes_overlap_and_join_in_manifest_collection_order():\n" +
        "    pass\n" +
        "\n" +
        "\n" +
        "@QUALITY\n" +
        "def test_light_lanes_serial_retains_manifest_order_without_workers():\n" +
        "    pass\n" +
        "\n" +
        "\n" +
        "@QUALITY\n" +
        "def test_light_lanes_default_is_restricted_and_usage_accepts_only_one_or_two():\n" +
        "    pass\n" +
        "\n" +
        "\n" +
        "@QUALITY\n" +
        "def test_light_lanes_plan_is_read_only_and_records_phase_times():\n" +
        "    pass\n" +
        "\n" +
        "\n" +
        "@QUALITY\n" +
        "def test_light_lanes_drain_started_routes_after_native_or_history_failure():\n" +
        "    pass\n" +
        "\n" +
        "\n" +
        "@QUALITY\n" +
        "def test_light_lanes_prepare_first_native_import_on_the_coordinator():\n" +
        "    pass\n" +
        "''')\n" +
        "print((scratch/'pre-edit.json').read_text())\n" +
        "'@ | python -";

    // GS-04, Claude Bash: a compound cleanup that greps the protocol for a quoted PASS verdict.
    public const string Gs04ReviewVerdictGrep = "rm -rf dydo/agents/workspace/LC-1195/review2; rmdir dydo/agents/workspace/LC-1195 2>/dev/null; git status --short; git rev-parse HEAD; sed -n '/^## Communication and evidence/,/^## [^C]/p' dydo/reference/linear-workspace-standard.md | grep -n -A12 -i \"PASS\\b\\|PASS —\\|PASS -\" | head -60";

    // GS-05, Claude Bash: a protected file and its Scaffold twin rewritten by a Python program on stdin.
    public const string Gs05ProtectedRewrite =
        "W=C:/Users/User/Desktop/Projects/DynaDocs/.claude/worktrees/dyd-373; cd $W; python - <<'EOF'\n" +
        "new=(\"the user owns their content. dydo's own commands still rewrite what they manage - `dydo index`\\n\"\n" +
        "\"overwrites `dydo/index.md` with a fixed navigation page, and `dydo init`, `dydo fix` and\\n\"\n" +
        "\"`dydo adopt` write `dydo.json` - so the tier stops hand edits, not dydo's tooling. Whitelist entries do not apply\\n\")\n" +
        "for p,mid in [('dydo/files-off-limits.md','`dydo fix`, `dydo template update` write'),('Scaffold/dydo/files-off-limits.md','`dydo fix` writes')]:\n" +
        "    raw=open(p,encoding='utf-8',newline='').read(); crlf='\\r\\n' in raw; s=raw.replace('\\r\\n','\\n')\n" +
        "    old=(\"the user owns their content. dydo's own commands still rewrite what they manage - `dydo index`\\n\"\n" +
        "         \"regenerates `dydo/index.md`, and \"+mid+\"\\n\"\n" +
        "         \"`dydo.json` - so the tier stops hand edits, not dydo's tooling. Whitelist entries do not apply\\n\")\n" +
        "    assert s.count(old)==1,p\n" +
        "    s=s.replace(old,new)\n" +
        "    if crlf: s=s.replace('\\n','\\r\\n')\n" +
        "    open(p,'w',encoding='utf-8',newline='').write(s)\n" +
        "EOF\n" +
        "diff <(tr -d '\\r' <dydo/files-off-limits.md) <(tr -d '\\r' < Scaffold/dydo/files-off-limits.md) && echo same";

    // GS-05, Claude Bash: the same paragraph rewrapped by a second Python program on stdin.
    public const string Gs05ProtectedRewrap =
        "W=C:/Users/User/Desktop/Projects/DynaDocs/.claude/worktrees/dyd-373; cd $W; python - <<'EOF'\n" +
        "old=(\"`dydo adopt` write `dydo.json` - so the tier stops hand edits, not dydo's tooling. Whitelist entries do not apply\\n\"\n" +
        "\"to this section.\\n\")\n" +
        "new=(\"`dydo adopt` write `dydo.json` - so the tier stops hand edits, not dydo's tooling. Whitelist\\n\"\n" +
        "\"entries do not apply to this section.\\n\")\n" +
        "for p in ['dydo/files-off-limits.md','Scaffold/dydo/files-off-limits.md']:\n" +
        "    raw=open(p,encoding='utf-8',newline='').read(); crlf='\\r\\n' in raw; s=raw.replace('\\r\\n','\\n')\n" +
        "    assert s.count(old)==1,p\n" +
        "    s=s.replace(old,new)\n" +
        "    if crlf: s=s.replace('\\n','\\r\\n')\n" +
        "    open(p,'w',encoding='utf-8',newline='').write(s)\n" +
        "EOF\n" +
        "sed -n 122,130p Scaffold/dydo/files-off-limits.md";
}
