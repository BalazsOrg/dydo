namespace DynaDocs.Tests.Statechart;

using System.Text.Json.Nodes;
using DynaDocs.Services.Statechart;
using DynaDocs.Tests.EndToEnd;

/// <summary>
/// <c>dydo statechart install-skill</c> through the built CLI, in a <see cref="StatechartSandbox"/>
/// whose PATH holds only a stand-in Node. Expected values come from
/// <c>dydo/reference/dydo-commands-utilities.md</c> (install-skill) and its Exit Codes table.
/// The projection into the agent discovery roots is the skill's own Node installer; these rows
/// prove dydo hands it the named project, and leave its output to that installer's tests.
/// </summary>
[Collection("EndToEnd")]
public sealed class StatechartInstallSkillTests : IDisposable
{
    private const string Receipt = ".statechart-skill.json";
    private readonly StatechartSandbox _sandbox;

    public StatechartInstallSkillTests(EndToEndFixture fixture)
    {
        _sandbox = new StatechartSandbox(fixture.DllPath);
        StatechartStandInRuntimes.WriteNode(_sandbox.Bin);
    }

    public void Dispose() => _sandbox.Dispose();

    private string Skill => Path.Combine(_sandbox.Project, "skills", "engineering", "statechart");

    private (int ExitCode, string Stdout, string Stderr) Install(string? root = null) =>
        _sandbox.Run(["install-skill", "--root", root ?? _sandbox.Project]);

    private IReadOnlyList<string> NodeCalls => StatechartStandInRuntimes.Calls(_sandbox.Bin, "node");

    [Fact]
    [Trait("Job", "contract: dydo-commands-utilities.md install-skill installs the embedded skill into the named project and projects it")]
    public void IntoAFreshProject_InstallsTheSkillWithItsReceiptAndRunsTheProjection()
    {
        var result = Install();

        Assert.True(result.ExitCode == 0, Describe(result));
        Assert.True(File.Exists(Path.Combine(Skill, "SKILL.md")), Describe(result));
        var receipt = ReadReceipt();
        Assert.Equal(new StatechartAssets().Release, receipt["release"]?.GetValue<string>());
        var recorded = Assert.IsType<JsonArray>(receipt["files"]).Select(row => row!["path"]!.GetValue<string>()).ToList();
        Assert.Contains("SKILL.md", recorded);
        var call = Assert.Single(NodeCalls);
        Assert.EndsWith($"setup-skills.mjs --root {_sandbox.Project} --skill statechart", call);
        Assert.Contains(StatechartStandInRuntimes.Answer("node"), result.Stdout);
        Assert.Empty(_sandbox.Server.Requests);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Job", "contract: dydo-commands-utilities.md install-skill replaces an unchanged skill from an earlier release")]
    public void AnUnchangedEarlierReleaseSkill_IsReplacedWithThisReleases(bool recordsItsFiles)
    {
        Assert.True(Install().ExitCode == 0);
        var current = File.ReadAllText(Path.Combine(Skill, "SKILL.md"));
        if (recordsItsFiles)
        {
            // An earlier release's bytes, under a receipt that records them.
            File.AppendAllText(Path.Combine(Skill, "SKILL.md"), "\nEarlier release wording.");
            Restamp(withFiles: true);
        }
        else
        {
            // A receipt without the record, over files that are already this release's.
            Restamp(withFiles: false);
        }

        var result = Install();

        Assert.True(result.ExitCode == 0, Describe(result));
        Assert.Equal(current, File.ReadAllText(Path.Combine(Skill, "SKILL.md")));
        Assert.Equal(new StatechartAssets().Release, ReadReceipt()["release"]?.GetValue<string>());
        Assert.IsType<JsonArray>(ReadReceipt()["files"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Job", "contract: dydo-commands-utilities.md install-skill leaves a local edit untouched and names the changed files and the remedy")]
    public void ALocallyEditedSkill_IsRefusedAndLeftAsItWas(bool recordsItsFiles)
    {
        Assert.True(Install().ExitCode == 0);
        Restamp(withFiles: recordsItsFiles);
        File.AppendAllText(Path.Combine(Skill, "SKILL.md"), "\nlocal edit");
        var before = _sandbox.Snapshot();
        var callsBefore = NodeCalls.Count;

        var result = Install();

        Assert.True(result.ExitCode == 2, Describe(result));
        Assert.Contains("SKILL.md", result.Stderr);
        Assert.Contains(StatechartRows.InstallCommand(_sandbox), result.Stderr.Split('\n'));
        Assert.Contains("outside skills/", result.Stderr);
        Assert.Contains("leave the newly installed files unchanged", result.Stderr);
        Assert.EndsWith("local edit", File.ReadAllText(Path.Combine(Skill, "SKILL.md")));
        Assert.Equal(before, _sandbox.Snapshot());
        Assert.Equal(callsBefore, NodeCalls.Count);
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-utilities.md install-skill leaves a foreign skill untouched and names the remedy")]
    public void AForeignSkill_IsRefusedAndLeftAsItWas()
    {
        Directory.CreateDirectory(Skill);
        File.WriteAllText(Path.Combine(Skill, "SKILL.md"), "human-owned");
        var before = _sandbox.Snapshot(_sandbox.Project);

        var result = Install();

        // The spec keeps the project untouched; extracting the embedded payload into the asset cache is allowed.
        Assert.True(result.ExitCode == 2, Describe(result));
        Assert.Contains(StatechartRows.InstallCommand(_sandbox), result.Stderr.Split('\n'));
        Assert.Contains("outside skills/", result.Stderr);
        Assert.Equal("human-owned", File.ReadAllText(Path.Combine(Skill, "SKILL.md")));
        Assert.Equal(before, _sandbox.Snapshot(_sandbox.Project));
        Assert.False(Directory.Exists(_sandbox.ManagedRoot("deps")));
        Assert.Empty(NodeCalls);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("relative")]
    [Trait("Job", "contract: dydo-commands-utilities.md install-skill needs an explicitly named absolute project; a tool error exits 2")]
    public void WithoutAnAbsoluteProjectRoot_ExitsTwoAndChangesNothing(string root)
    {
        var before = _sandbox.Snapshot();

        // Run beside the project, so a relative root that were resolved would name the real project.
        var result = root == "missing"
            ? _sandbox.Run(["install-skill"], cwd: _sandbox.Root)
            : _sandbox.Run(["install-skill", "--root", "project"], cwd: _sandbox.Root);

        Assert.True(result.ExitCode == 2, Describe(result));
        Assert.StartsWith("Statechart: ", result.Stderr);
        Assert.Equal(before, _sandbox.Snapshot());
        Assert.Empty(NodeCalls);
    }

    // about-dynadocs.md: a project keeps setup-skills.mjs at its root, copied from the dydo repository.
    [Fact]
    [Trait("Job", "contract: dydo-commands-utilities.md install-skill leaves the project's own setup script untouched and projects through this release's embedded installer, not the project's")]
    public void AProjectsOwnSetupScript_IsLeftUntouched_AndTheEmbeddedInstallerRuns()
    {
        var script = Path.Combine(_sandbox.Project, "setup-skills.mjs");
        File.WriteAllText(script, "// the project's own copy\n");
        var assets = new StatechartAssets();
        var embedded = _sandbox.Inside(_sandbox.ManagedRoot("assets"), assets.Release, assets.Digest, "setup-skills.mjs");

        var result = Install();

        Assert.True(result.ExitCode == 0, Describe(result));
        Assert.Equal("// the project's own copy\n", File.ReadAllText(script));
        Assert.True(File.Exists(embedded), embedded);
        Assert.Equal($"{embedded} --root {_sandbox.Project} --skill statechart", Assert.Single(NodeCalls));
    }

    private JsonObject ReadReceipt() => Assert.IsType<JsonObject>(JsonNode.Parse(File.ReadAllText(Path.Combine(Skill, Receipt))));

    // The receipt as an earlier dydo release wrote it, with or without the record of its files.
    private void Restamp(bool withFiles)
    {
        var receipt = new JsonObject { ["schema"] = 1, ["protocol"] = 1, ["release"] = "0.0.1",
            ["payload"] = "earlier-payload", ["lock"] = "earlier-lock" };
        if (withFiles) receipt["files"] = StatechartInventory.Capture(Skill, Receipt);
        File.WriteAllText(Path.Combine(Skill, Receipt), receipt.ToJsonString());
    }

    private static string Describe((int ExitCode, string Stdout, string Stderr) result) =>
        $"exit {result.ExitCode}\nstdout: {result.Stdout}\nstderr: {result.Stderr}";
}
