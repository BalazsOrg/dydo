namespace DynaDocs.Tests.Merge;

using DynaDocs.Commands;
using DynaDocs.Utils;
using DynaDocs.Tests.Integration;
using Dytest.TestTags;
using static MergeScenario;

/// <summary>
/// What the checkout's own git brings to <c>dydo merge</c>: its leftovers change no answer, and a git that cannot merge there is a
/// tool error that says why and what to do, never a conflict the captain is sent to resolve.
/// </summary>
[Collection("Integration")]
public sealed class CheckoutGitTests : IDisposable
{
    private readonly RealMerge _m = new("git@github.com:acme/widgets.git");
    private readonly string? _path = Environment.GetEnvironmentVariable("PATH");

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("PATH", _path);
        _m.Dispose();
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Trap("a leftover .git/info/grafts showed the target holding a commit it lacks, and an unreviewed merge passed as a sync")]
    [Trait("Job", "trap: DYD-3844 (a leftover .git/info/grafts showed the target holding a commit it lacks, and an unreviewed merge passed as a sync)")]
    public void ALeftoverGraftsFile_ChangesNoAnswer()
    {
        _m.Diverge();
        _m.Reviewed = _m.Head;
        _m.Run("switch", "-c", "other", _m.Base);
        var other = _m.Commit("unreviewed work", ("other.txt", "other\n"));
        var merge = _m.MergeInto("ticket", "other");
        var before = _m.Merge(dryRun: true);
        var info = Directory.CreateDirectory(Path.Combine(_m.Scenario.Root, ".git", "info")).FullName;
        File.WriteAllText(Path.Combine(info, "grafts"), $"{_m.Tip} {_m.Base} {other}\n");

        var after = _m.Merge(dryRun: true);

        Assert.True(after.Exit == 1, $"exit {after.Exit}, expected 1: {after.Stdout}{after.Stderr}");
        Assert.Contains($"{merge[..12]} merges {other[..12]}, which {Target} does not contain", after.Stderr);
        Assert.Equal(before, after);
    }
}
