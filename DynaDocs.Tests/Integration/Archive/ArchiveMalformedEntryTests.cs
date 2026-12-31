namespace DynaDocs.Tests.Integration.Archive;

using System.Text.Json.Nodes;
using DynaDocs.Services;
using Dytest.TestTags;

[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveMalformedEntryTests : ArchiveCaseBase
{
    private static readonly DateTimeOffset LongAgo = DateTimeOffset.UtcNow.AddDays(-40);

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Trap("the old MalformedManifestFields row (null files or tips, an invalid local OID or a zero primary OID refuse the restore before any ref, and survive expiry with a diagnostic)")]
    [Trait("Job", "trap: the old MalformedManifestFields row (null files or tips, an invalid local OID or a zero primary OID refuse the restore before any ref, and survive expiry with a diagnostic)")]
    [InlineData("files", null)]
    [InlineData("tips", null)]
    [InlineData("localOid", "invalid")]
    [InlineData("primaryOid", "0000000000000000000000000000000000000000")]
    public async Task AMalformedBranchManifest_RefusesTheRestore_AndSurvivesExpiry(string field, string? value)
    {
        Branch("topic");
        var id = await ArchivedLongAgoAsync("branch", "topic");
        Damage(id, json => json[field] = value);

        await AssertRefusedThenRetainedAsync(id, null);
    }

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("the old UnsupportedInputManifest row (missing, unknown, unhashed or inconsistent repository inputs, or an unsupported version, refuse a worktree restore before any ref, and survive expiry with a diagnostic)")]
    [Trait("Job", "trap: the old UnsupportedInputManifest row (missing, unknown, unhashed or inconsistent repository inputs, or an unsupported version, refuse a worktree restore before any ref, and survive expiry with a diagnostic)")]
    [InlineData("a missing input")]
    [InlineData("an input outside the repository")]
    [InlineData("a missing payload hash")]
    [InlineData("an input hash that differs")]
    [InlineData("no inputs")]
    [InlineData("a version before inputs")]
    [InlineData("a future version")]
    public async Task ADamagedInputManifest_RefusesTheWorktreeRestore_AndSurvivesExpiry(string change)
    {
        var exclude = Path.Combine(TestDir, ".git", "info", "exclude");
        Directory.CreateDirectory(Path.GetDirectoryName(exclude)!);
        File.WriteAllText(exclude, "local-only.log\n");
        File.WriteAllText(Path.Combine(TestDir, ".git", "info", "attributes"), "*.txt text eol=lf\n");
        var tree = Worktree("topic");
        var id = await ArchivedLongAgoAsync("worktree", tree);
        Damage(id, json =>
        {
            switch (change)
            {
                case "a missing input": json["gitInputs"]!.AsObject().Remove("info/attributes"); break;
                case "an input outside the repository": json["gitInputs"]!["../outside"] = json["gitInputs"]!["info/attributes"]!.GetValue<string>(); break;
                case "a missing payload hash": json["payloadHashes"]!.AsObject().Remove("git-inputs/info/attributes"); break;
                case "an input hash that differs": json["gitInputs"]!["info/attributes"] = "wrong"; break;
                case "no inputs": json["gitInputs"] = null; break;
                case "a version before inputs": json["version"] = 1; json.AsObject().Remove("gitInputs"); break;
                default: json["version"] = 3; break;
            }
        });

        await AssertRefusedThenRetainedAsync(id, tree);
    }

    private async Task<string> ArchivedLongAgoAsync(params string[] target)
    {
        (await ArchiveWithAsync(new SafeDeleteDependencies { Now = () => LongAgo }, target)).AssertSuccess();
        return ArchiveIds().Single();
    }

    private void Damage(string id, Action<JsonNode> change)
    {
        var path = Path.Combine(ArchiveRoot, id, "manifest.json");
        var json = JsonNode.Parse(File.ReadAllText(path))!;
        change(json);
        File.WriteAllText(path, json.ToJsonString());
    }

    private async Task AssertRefusedThenRetainedAsync(string id, string? tree)
    {
        var restore = await DydoAsync("archive", "restore", id);

        Assert.True(restore.ExitCode == 2, $"the damaged archive restored: exit {restore.ExitCode}\n{restore.Stdout}{restore.Stderr}");
        Assert.Null(Ref("refs/heads/topic"));
        Assert.Equal("", Git("for-each-ref", $"refs/dydo-restored/{id}/"));
        if (tree != null)
            Assert.False(Directory.Exists(tree), "the refused restore rebuilt the worktree");

        Branch("trigger");
        var purge = await DydoAsync("archive", "branch", "trigger");

        purge.AssertSuccess();
        Assert.True(Directory.Exists(Path.Combine(ArchiveRoot, id)), "the purging run removed the damaged entry");
        Assert.Contains($"Retained unrecognized/incomplete archive {id}", purge.Stdout);
    }
}
