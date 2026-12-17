namespace DynaDocs.Tests.Map;

using System.Net;
using System.Text.Json;
using static LinearJson;

/// <summary>
/// Saved maps: <c>GET /api/saved</c> answers the last successful map of a Project from the cache under
/// <c>DYDO_MAP_CACHE_DIR</c>, never from Linear, and survives a restart; credentials, endpoints and
/// Projects each have their own; unusable files are misses that never fail a fresh read
/// (dydo-commands-linear.md dydo map; DR 052 amendment 2026-10-04).
/// </summary>
public sealed class MapMemoryTests : IDisposable
{
    private readonly FakeLinear _linear = new();
    private readonly LinearIsolation _env;

    public MapMemoryTests() => _env = new LinearIsolation(_linear.Endpoint);

    public void Dispose()
    {
        _env.Dispose();
        _linear.Dispose();
    }

    private void Titled(string title) =>
        _linear.Serve(_ => IssuesPage(Node(Issue(1))).Replace("Issue 1", title, StringComparison.Ordinal));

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
        var before = _linear.Calls.Count;
        Answer? saved = null;
        await MapRun.Serve(async browser => saved = await browser.Saved(project), "--no-browser");
        return (SavedTitle(saved!), _linear.Calls.Count - before);
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-linear.md dydo map (/api/saved is { \"snapshot\": null } on a miss, without reading Linear)")]
    public async Task AFirstVisit_IsAnExplicitMiss_WithoutReadingLinear()
    {
        Answer? saved = null;
        await MapRun.Serve(async browser => saved = await browser.Saved(), "--no-browser");

        Assert.Equal(JsonValueKind.Null, saved!.Json.GetProperty("snapshot").ValueKind);
        Assert.Empty(_linear.Calls);
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-linear.md dydo map (a saved map has graph and UTC fetchedAt; it outlives the process; reading it reads no Linear)")]
    public async Task AFreshMap_IsSaved_WithItsUtcTime_AndOutlivesARestart()
    {
        var before = DateTimeOffset.UtcNow;
        Answer? saved = null;
        Titled("First");
        await MapRun.Serve(async browser =>
        {
            await browser.Graph();
            saved = await browser.Saved();
        }, "--no-browser");

        Assert.Equal("First", SavedTitle(saved!));
        var fetchedAt = saved!.Json.GetProperty("snapshot").GetProperty("fetchedAt").GetDateTimeOffset();
        Assert.Equal(TimeSpan.Zero, fetchedAt.Offset);
        Assert.InRange(fetchedAt, before.AddSeconds(-1), DateTimeOffset.UtcNow.AddSeconds(1));
        Assert.Equal(("First", 0), await SavedInNewRun());
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-linear.md dydo map (a failed fetch keeps the saved map; a successful one replaces it)")]
    public async Task AFailedFetch_KeepsTheSavedMap_AndASuccessfulOne_ReplacesIt()
    {
        await Open("Saved");
        _linear.Fail(400, RejectedKey);
        Answer? failed = null;
        await MapRun.Serve(async browser => failed = await browser.Graph(), "--no-browser");

        Assert.Equal(HttpStatusCode.BadGateway, failed!.Status);
        Assert.Equal("Saved", (await SavedInNewRun()).Title);

        await Open("Recovered");
        Assert.Equal("Recovered", (await SavedInNewRun()).Title);
    }

    [Theory]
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
            case "another Project": project = "11111111-2222-3333-4444-555555555555"; break;
            case "a rotated key": _env.Set("LINEAR_API_KEY", "lin_api_rotated_key"); break;
            default: _env.Set("DYDO_LINEAR_ENDPOINT", elsewhere.Endpoint.AbsoluteUri); break;
        }

        Assert.Equal((null, 0), await SavedInNewRun(project));
        Assert.Empty(elsewhere.Calls);
    }

    [Fact]
    [Trait("Job", "contract: DR 052 amendment 2026-10-04 (a hashed canonical Project ID names the file, so any spelling of the UUID finds it)")]
    public async Task TheSavedMap_IsFound_ByAnySpellingOfTheProjectUuid()
    {
        await Open("Canonical");

        Assert.Equal(("Canonical", 0), await SavedInNewRun(ProjectId.ToUpperInvariant()));
    }

    [Fact]
    [Trait("Job", "contract: DR 052 amendment 2026-10-04 (the key is never stored; the cache lives under DYDO_MAP_CACHE_DIR)")]
    public async Task TheCache_HoldsTheMap_NeverTheKey_OnlyUnderItsRoot()
    {
        var outside = _env.Listing().Keys.ToHashSet();

        await Open("Keyless");

        var files = _env.CacheFiles();
        Assert.Single(files);
        Assert.DoesNotContain(FakeLinear.Key, File.ReadAllText(files[0]));
        Assert.DoesNotContain(FakeLinear.Key, string.Join("/", files));
        Assert.Equal(outside, _env.Listing().Keys.Where(path => !path.StartsWith("cache", StringComparison.Ordinal)).ToHashSet());
    }

    [Theory]
    [Trait("Job", "contract: dydo-commands-linear.md dydo map (corrupt or inaccessible files are misses; cache I/O never fails a fresh read)")]
    [InlineData("corrupt")]
    [InlineData("incompatible")]
    [InlineData("for another Project")]
    [InlineData("unreadable")]
    [InlineData("unwritable")]
    public async Task AnUnusableCache_IsAMiss_AndAFreshMapStillLoads(string damage)
    {
        await Open("Old");
        var file = Assert.Single(_env.CacheFiles());
        var json = File.ReadAllText(file);
        switch (damage)
        {
            case "corrupt": File.WriteAllText(file, "broken"); break;
            case "incompatible": File.WriteAllText(file, json.Replace("\"version\":1", "\"version\":999", StringComparison.Ordinal)); break;
            case "for another Project": File.WriteAllText(file, json.Replace(ProjectId, "11111111-2222-3333-4444-555555555555", StringComparison.Ordinal)); break;
            case "unreadable": File.Delete(file); Directory.CreateDirectory(file); break;
            default: Directory.Delete(_env.Cache, true); File.WriteAllText(_env.Cache, "a file where the cache folder goes"); break;
        }

        Assert.Null((await SavedInNewRun()).Title);
        Titled("Fresh");
        Answer? fresh = null;
        await MapRun.Serve(async browser => fresh = await browser.Graph(), "--no-browser");
        Assert.Equal(HttpStatusCode.OK, fresh!.Status);
        Assert.Equal("Fresh", fresh.Json.GetProperty("issues")[0].GetProperty("title").GetString());
    }

    [Fact]
    [Trait("Job", "contract: DR 052 amendment 2026-10-04 (same-Project fresh reads serialize through commit; the last one is saved whole)")]
    public async Task SimultaneousReadsOfOneProject_TakeTurns_AndLeaveOneCompleteMap()
    {
        var count = 0;
        _linear.Answer = async _ =>
        {
            var n = Interlocked.Increment(ref count);
            await Task.Delay(100);
            return (200, IssuesPage(Node(Issue(1))).Replace("Issue 1", $"Read {n}", StringComparison.Ordinal));
        };

        await MapRun.Serve(async browser =>
            Assert.All(await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => browser.Graph())),
                answer => Assert.Equal(HttpStatusCode.OK, answer.Status)), "--no-browser");

        Assert.Equal(1, _linear.MostAtOnce);
        Assert.Equal(4, count);
        Assert.Single(_env.CacheFiles());
        Assert.Equal("Read 4", (await SavedInNewRun()).Title);
    }

    [Fact]
    [Trait("Job", "contract: DR 052 amendment 2026-10-04 (server requests are independent and drain on shutdown)")]
    public async Task ASavedMap_AnswersWhileAnotherFetchWaits_AndShutdownDoesNotWaitForLinear()
    {
        await Open("Saved B");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _linear.Answer = async _ =>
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
