namespace DynaDocs.Tests.Statechart;

using System.Text.Json.Nodes;
using DynaDocs.Services.Statechart;
using DynaDocs.Tests.EndToEnd;
using static StatechartRows;

/// <summary>
/// <c>dydo statechart SPEC --skill DIR</c> through the built CLI, in a <see cref="StatechartSandbox"/> whose
/// PATH holds only a stand-in Node for <c>install-skill</c>'s projection. Expected values come from
/// <c>dydo/reference/dydo-commands-utilities.md</c> (<c>dydo statechart</c> and <c>install-skill</c>):
/// the installed skill is verified before anything else, and an unchanged skill from an earlier
/// release is refused with the command that updates it.
/// </summary>
[Collection("EndToEnd")]
public sealed class StatechartSkillCheckTests : IDisposable
{
    private readonly StatechartSandbox _sandbox;

    public StatechartSkillCheckTests(EndToEndFixture fixture)
    {
        _sandbox = new StatechartSandbox(fixture.DllPath);
        StatechartStandInRuntimes.WriteNode(_sandbox.Bin);
        Model(_sandbox);
        var installed = _sandbox.Run(["install-skill", "--root", _sandbox.Project]);
        Assert.True(installed.ExitCode == 0, Describe(installed));
    }

    public void Dispose() => _sandbox.Dispose();

    private string Skill => Path.Combine(_sandbox.Project, "skills", "engineering", "statechart");

    [Fact]
    [Trait("Job", "contract: dydo-commands-utilities.md statechart --skill accepts this release's unedited installed skill and goes on to the prerequisites")]
    public void ThisReleasesInstalledSkill_IsAccepted()
    {
        var result = _sandbox.Run([Spec, "--skill", Skill]);

        // The sandbox PATH holds only a compatible Node, so the run goes on to plan the rest.
        Assert.Equal(["java", "pele", "tlc"], Missing(Plan(result)).Order(StringComparer.Ordinal));
    }

    // An earlier release's receipt differs in one identity at a time; each alone makes the skill not this release's.
    [Theory]
    [InlineData("edited")]
    [InlineData("release")]
    [InlineData("protocol")]
    [InlineData("payload")]
    [InlineData("lock")]
    [Trait("Job", "contract: dydo-commands-utilities.md statechart --skill refuses an installed skill that fails verification, before any plan; an unchanged skill whose release, protocol, payload or lock identity is not this release's is refused with the install-skill command")]
    public void AnInstalledSkillThatIsNotThisReleases_IsRefusedBeforeAnyPlan(string skill)
    {
        if (skill == "edited") File.AppendAllText(Path.Combine(Skill, "SKILL.md"), "\nA local edit.");
        else
        {
            var receipt = Path.Combine(Skill, ".statechart-skill.json");
            var identity = JsonNode.Parse(File.ReadAllText(receipt))!.AsObject();
            identity[skill] = skill == "protocol" ? JsonValue.Create(2) : JsonValue.Create("earlier-" + skill);
            File.WriteAllText(receipt, identity.ToJsonString());
        }
        var skillBefore = _sandbox.Snapshot(Skill);

        var result = _sandbox.Run([Spec, "--skill", Skill]);

        Assert.True(result.ExitCode == 2, Describe(result));
        Assert.Contains(InstallCommand(_sandbox), result.Stderr.Split('\n'));
        if (skill == "edited")
        {
            Assert.Contains("SKILL.md", result.Stderr);
            Assert.Contains("leave the newly installed files unchanged", result.Stderr);
        }
        Assert.Empty(SavedRequests(_sandbox));
        Assert.Empty(_sandbox.Server.Requests);
        Assert.Equal(skillBefore, _sandbox.Snapshot(Skill));
    }
}
