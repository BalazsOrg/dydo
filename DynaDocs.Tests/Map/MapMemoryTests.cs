namespace DynaDocs.Tests.Map;

using System.Net;
using System.Text.Json;
using Dytest.TestTags;
using static LinearJson;

public sealed class MapMemoryTests : IDisposable
{
    private const string OtherProjectId = "11111111-2222-3333-4444-555555555555";

    private readonly LinearCase _case = LinearCase.Start();

    private FakeLinear Linear => _case.Linear;

    private LinearIsolation Env => _case.Env;

    public void Dispose() => _case.Dispose();

    private void Titled(string title) =>
        Linear.Serve(call => IssuesPage(Node(Issue(1)), projectId: call.Var("projectId")!).Replace("Issue 1", title, StringComparison.Ordinal));

    internal static string Populated(LinearCall call, string title) => call.Operation == "MapLinkedIssues"
        ? LinkedPage(Issue(9, "completed", InOther))
        : IssuesPage(string.Join(",",
        Node(Issue(1, assignee: "Ada", labels: Labels("Feature")), relations: Connection(Outgoing("r-rel", "related", Issue(2)))),
        Node(Issue(2, "started", parent: Parent(1)),
            inverseRelations: Connection(string.Join(",", Incoming("r-rel", "related", Issue(1)),
                Incoming("r-ext", "blocks", Issue(9, "completed", InOther))))))).Replace("Issue 1", title, StringComparison.Ordinal);

    private static string? SavedTitle(Answer saved)
    {
        Assert.Equal(HttpStatusCode.OK, saved.Status);
        var snapshot = saved.Json.GetProperty("snapshot");
        return snapshot.ValueKind == JsonValueKind.Null
            ? null
            : snapshot.GetProperty("graph").GetProperty("issues")[0].GetProperty("title").GetString();
    }

    private async Task Open(string title)
    {
        Titled(title);
        await MapRun.Serve(async browser => Assert.Equal(HttpStatusCode.OK, (await browser.Graph()).Status), "--no-browser");
    }

    private async Task<(string? Title, int LinearCalls)> SavedInNewRun(string project = ProjectId)
    {
        var before = Linear.Calls.Count;
        Answer? saved = null;
        await MapRun.Serve(async browser => saved = await browser.Saved(project), "--no-browser");
        return (SavedTitle(saved!), Linear.Calls.Count - before);
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("dydo-commands-linear.md dydo map (/api/saved is { \"snapshot\": null } on a miss, without reading Linear)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo map (/api/saved is { \"snapshot\": null } on a miss, without reading Linear)")]
    public async Task AFirstVisit_IsAnExplicitMiss_WithoutReadingLinear()
    {
        Answer? saved = null;
        await MapRun.Serve(async browser => saved = await browser.Saved(), "--no-browser");

        Assert.Equal(JsonValueKind.Null, saved!.Json.GetProperty("snapshot").ValueKind);
        Assert.Empty(Linear.Calls);
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("dydo-commands-linear.md dydo map (a saved map is the whole graph with a UTC fetchedAt; it outlives the process; reading it reads no Linear)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo map (a saved map is the whole graph with a UTC fetchedAt; it outlives the process; reading it reads no Linear)")]
    public async Task AFreshMap_IsSavedWhole_WithItsUtcTime_AndOutlivesARestart()
    {
        var before = DateTimeOffset.UtcNow;
        Answer? fresh = null, saved = null;
        Linear.Serve(call => Populated(call, "First"));
        await MapRun.Serve(async browser =>
        {
            fresh = await browser.Graph();
            saved = await browser.Saved();
        }, "--no-browser");

        Assert.Equal(3, fresh!.Json.GetProperty("issues").GetArrayLength() + fresh.Json.GetProperty("external").GetArrayLength());
        Assert.True(System.Text.Json.Nodes.JsonNode.DeepEquals(
            System.Text.Json.Nodes.JsonNode.Parse(fresh.Body),
            System.Text.Json.Nodes.JsonNode.Parse(saved!.Json.GetProperty("snapshot").GetProperty("graph").GetRawText())), saved.Body);
        var fetchedAt = saved!.Json.GetProperty("snapshot").GetProperty("fetchedAt").GetDateTimeOffset();
        Assert.Equal(TimeSpan.Zero, fetchedAt.Offset);
        Assert.InRange(fetchedAt, before.AddSeconds(-1), DateTimeOffset.UtcNow.AddSeconds(1));
        Assert.Equal(("First", 0), await SavedInNewRun());
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("dydo-commands-linear.md dydo map (a failed fetch keeps the saved map; a successful one replaces it)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo map (a failed fetch keeps the saved map; a successful one replaces it)")]
    public async Task AFailedFetch_KeepsTheSavedMap_AndASuccessfulOne_ReplacesIt()
    {
        await Open("Saved");
        Linear.Fail(400, RejectedKey);
        Answer? failed = null;
        await MapRun.Serve(async browser => failed = await browser.Graph(), "--no-browser");

        Assert.Equal(HttpStatusCode.BadGateway, failed!.Status);
        Assert.Equal("Saved", (await SavedInNewRun()).Title);

        await Open("Recovered");
        Assert.Equal("Recovered", (await SavedInNewRun()).Title);
    }

    [Theory]
    [Feature("dydo.map"), EndToEndTest, Contract("DR 052 amendment 2026-10-04 (opaque endpoint and key partitions; key rotation starts cold; one map per Project)")]
    [Trait("Job", "contract: DR 052 amendment 2026-10-04 (opaque endpoint and key partitions; key rotation starts cold; one map per Project)")]
    [InlineData("another Project")]
    [InlineData("a rotated key")]
    [InlineData("another endpoint")]
    public async Task EachProjectKeyAndEndpoint_HasItsOwnSavedMap(string change)
    {
        await Open("Private");
        using var elsewhere = new FakeLinear();
        var project = ProjectId;
        switch (change)
        {
            case "another Project": project = OtherProjectId; break;
            case "a rotated key": Env.Set("LINEAR_API_KEY", "lin_api_rotated_key"); break;
            default: Env.Set("DYDO_LINEAR_ENDPOINT", elsewhere.Endpoint.AbsoluteUri); break;
        }

        Assert.Equal((null, 0), await SavedInNewRun(project));
        Assert.Empty(elsewhere.Calls);
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("dydo-commands-linear.md dydo map (the latest map of each opened Project is kept; saving one never replaces another)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo map (the latest map of each opened Project is kept; saving one never replaces another)")]
    public async Task SavingOneProject_KeepsAnothersSavedMap()
    {
        Titled("Project A");
        await MapRun.Serve(async browser => Assert.Equal(HttpStatusCode.OK, (await browser.Graph()).Status), "--no-browser");
        Titled("Project B");
        await MapRun.Serve(async browser => Assert.Equal(HttpStatusCode.OK, (await browser.Graph(OtherProjectId)).Status), "--no-browser");

        Assert.Equal(("Project A", 0), await SavedInNewRun());
        Assert.Equal(("Project B", 0), await SavedInNewRun(OtherProjectId));
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("DR 052 amendment 2026-10-04 (a hashed canonical Project ID names the file, so any spelling of the UUID finds it)")]
    [Trait("Job", "contract: DR 052 amendment 2026-10-04 (a hashed canonical Project ID names the file, so any spelling of the UUID finds it)")]
    public async Task TheSavedMap_IsFound_ByAnySpellingOfTheProjectUuid()
    {
        await Open("Canonical");

        Assert.Equal(("Canonical", 0), await SavedInNewRun(ProjectId.ToUpperInvariant()));
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("DR 052 amendment 2026-10-04 (the key is never stored; the cache lives under DYDO_MAP_CACHE_DIR)")]
    [Trait("Job", "contract: DR 052 amendment 2026-10-04 (the key is never stored; the cache lives under DYDO_MAP_CACHE_DIR)")]
    public async Task TheCache_HoldsTheMap_NeverTheKey_OnlyUnderItsRoot()
    {
        var outside = Env.Listing().Keys.ToHashSet();

        await Open("Keyless");

        var files = Env.CacheFiles();
        Assert.Single(files);
        Assert.DoesNotContain(FakeLinear.Key, File.ReadAllText(files[0]));
        Assert.DoesNotContain(FakeLinear.Key, string.Join("/", files));
        Assert.Equal(outside, Env.Listing().Keys.Where(path => !path.StartsWith("cache", StringComparison.Ordinal)).ToHashSet());
    }

    [SkippableFact]
    [Feature("dydo.map"), EndToEndTest, Trap("on an account with no local application data folder yet, dydo map saved its Linear snapshots under ./dydo/map, where they could be committed")]
    [Trait("Job", "trap: DYD-3752 on an account with no local application data folder yet, dydo map saved its Linear snapshots under ./dydo/map, where they could be committed")]
    public async Task BeforeTheAccountHasItsDataFolder_TheMapIsSavedUnderHome_NotInTheProject()
    {
        Skip.If(OperatingSystem.IsWindows(), "the folder comes with the user account on Windows");
        Env.Set("DYDO_MAP_CACHE_DIR", null);
        Env.Set("XDG_DATA_HOME", null);

        await Open("Private");

        Assert.Empty(Directory.GetFileSystemEntries(Env.Project));
        var saved = Assert.Single(Directory.GetFiles(Path.Combine(Env.Scratch, "home"), "*", SearchOption.AllDirectories));
        Assert.Contains($"{Path.DirectorySeparatorChar}{Path.Combine("dydo", "map")}{Path.DirectorySeparatorChar}", saved, StringComparison.Ordinal);
        Assert.Equal(("Private", 0), await SavedInNewRun());
    }

    [Theory]
    [Feature("dydo.map"), EndToEndTest, Contract("dydo-commands-linear.md dydo map (corrupt or inaccessible files are misses; cache I/O never fails a fresh read)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo map (corrupt or inaccessible files are misses; cache I/O never fails a fresh read)")]
    [InlineData("corrupt")]
    [InlineData("incompatible")]
    [InlineData("for another Project")]
    [InlineData("unreadable")]
    [InlineData("unwritable")]
    public async Task AnUnusableCache_IsAMiss_AndAFreshMapStillLoads(string damage)
    {
        await Open("Old");
        var file = Assert.Single(Env.CacheFiles());
        var json = File.ReadAllText(file);
        switch (damage)
        {
            case "corrupt": File.WriteAllText(file, "broken"); break;
            case "incompatible": File.WriteAllText(file, json.Replace("\"version\":5", "\"version\":4", StringComparison.Ordinal)); break;
            case "for another Project": File.WriteAllText(file, json.Replace(ProjectId, OtherProjectId, StringComparison.Ordinal)); break;
            case "unreadable": File.Delete(file); Directory.CreateDirectory(file); break;
            default: Directory.Delete(Env.Cache, true); File.WriteAllText(Env.Cache, "a file where the cache folder goes"); break;
        }

        Assert.Null((await SavedInNewRun()).Title);
        Titled("Fresh");
        Answer? fresh = null;
        await MapRun.Serve(async browser => fresh = await browser.Graph(), "--no-browser");
        Assert.Equal(HttpStatusCode.OK, fresh!.Status);
        Assert.Equal("Fresh", fresh.Json.GetProperty("issues")[0].GetProperty("title").GetString());

        Assert.DoesNotContain(Env.CacheFiles(), path => path.EndsWith(".tmp", StringComparison.Ordinal));
        if (damage == "unreadable")
            Assert.Equal([file], Directory.GetFileSystemEntries(Path.GetDirectoryName(file)!));
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("DR 052 amendment 2026-10-04 (same-Project fresh reads serialize through commit; the last one is saved whole)")]
    [Trait("Job", "contract: DR 052 amendment 2026-10-04 (same-Project fresh reads serialize through commit; the last one is saved whole)")]
    public async Task SimultaneousReadsOfOneProject_TakeTurns_AndLeaveOneCompleteMap()
    {
        var count = 0;
        Linear.Answer = async _ =>
        {
            var n = Interlocked.Increment(ref count);
            await Task.Delay(100);
            return (200, IssuesPage(Node(Issue(1))).Replace("Issue 1", $"Read {n}", StringComparison.Ordinal));
        };

        await MapRun.Serve(async browser =>
            Assert.All(await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => browser.Graph())),
                answer => Assert.Equal(HttpStatusCode.OK, answer.Status)), "--no-browser");

        Assert.Equal(1, Linear.MostAtOnce);
        Assert.Equal(4, count);
        Assert.Single(Env.CacheFiles());
        Assert.Equal("Read 4", (await SavedInNewRun()).Title);
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("DR 052 amendment 2026-10-04 (server requests are independent and drain on shutdown)")]
    [Trait("Job", "contract: DR 052 amendment 2026-10-04 (server requests are independent and drain on shutdown)")]
    public async Task ASavedMap_AnswersWhileAnotherFetchWaits_AndShutdownDoesNotWaitForLinear()
    {
        await Open("Saved B");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Linear.Answer = async _ =>
        {
            entered.TrySetResult();
            await release.Task;
            return (200, NoProjectAnswer);
        };
        Task<Answer>? waiting = null;
        string? saved = null;

        try
        {
            var stopped = MapRun.Serve(async browser =>
            {
                waiting = browser.Graph("22222222-2222-3333-4444-555555555555");
                await entered.Task.WaitAsync(TimeSpan.FromSeconds(30));
                saved = SavedTitle(await browser.Saved());
            }, "--no-browser");

            var (code, _, _) = await stopped.WaitAsync(TimeSpan.FromSeconds(30));
            Assert.Equal(0, code);
            Assert.False(release.Task.IsCompleted);
        }
        finally
        {
            release.TrySetResult();
        }

        Assert.Equal("Saved B", saved);
        await Record.ExceptionAsync(() => waiting!.WaitAsync(TimeSpan.FromSeconds(30)));
        Assert.True(waiting!.IsCompleted);
    }
}
