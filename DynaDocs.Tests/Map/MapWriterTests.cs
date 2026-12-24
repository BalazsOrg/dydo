namespace DynaDocs.Tests.Map;

using System.Net;
using System.Text.Json.Nodes;
using static LinearJson;

/// <summary>
/// How a saved map is committed (DR 052 amendment 2026-10-04): a failed write leaves the valid old snapshot
/// and no temporary file, and separate <c>dydo map</c> processes saving at once leave one complete map,
/// the whole graph of one of their reads.
/// </summary>
public sealed class MapWriterTests : IDisposable
{
    private readonly LinearCase _case = LinearCase.Start();

    private FakeLinear Linear => _case.Linear;

    private LinearIsolation Env => _case.Env;

    public void Dispose() => _case.Dispose();

    private async Task<Answer> SavedInNewRun()
    {
        Answer? saved = null;
        await MapRun.Serve(async browser => saved = await browser.Saved(), "--no-browser");
        Assert.Equal(HttpStatusCode.OK, saved!.Status);
        return saved;
    }

    private static JsonNode? SavedGraph(Answer saved) =>
        JsonNode.Parse(saved.Json.GetProperty("snapshot").GetProperty("graph").GetRawText());

    [SkippableFact]
    [Trait("Job", "contract: DR 052 amendment 2026-10-04 (failed writes leave a valid old snapshot intact; cache I/O never fails a fresh read)")]
    public async Task AFailedWrite_KeepsTheOldSnapshot_AndLeavesNoTemporaryFile()
    {
        Skip.If(OperatingSystem.IsWindows(), "a read-only folder cannot refuse a new file on Windows");
        Skip.If(Environment.UserName == "root", "root writes into a read-only folder");
        Linear.Serve(call => MapMemoryTests.Populated(call, "Old"));
        await MapRun.Serve(async browser => await browser.Graph(), "--no-browser");
        var old = SavedGraph(await SavedInNewRun());
        var partition = Path.GetDirectoryName(Assert.Single(Env.CacheFiles()))!;

        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(partition, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        Answer? fresh = null;
        try
        {
            Linear.Serve(call => MapMemoryTests.Populated(call, "New"));
            await MapRun.Serve(async browser => fresh = await browser.Graph(), "--no-browser");
        }
        finally
        {
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(partition, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        Assert.Equal(HttpStatusCode.OK, fresh!.Status);
        Assert.Contains(fresh.Json.GetProperty("issues").EnumerateArray(), issue => issue.GetProperty("title").GetString() == "New");
        Assert.True(JsonNode.DeepEquals(old, SavedGraph(await SavedInNewRun())));
        Assert.Single(Env.CacheFiles());
    }

    [Fact]
    [Trait("Job", "contract: DR 052 amendment 2026-10-04 (across processes the last successful complete commit wins: one complete map, no temporary file)")]
    public async Task SeparateProcessesSavingAtOnce_LeaveOneCompleteMap()
    {
        // A rendezvous: no read is answered until all three processes are reading at once, so their
        // commits race rather than follow each other.
        var reads = 0;
        var allReading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Linear.Answer = async call =>
        {
            if (call.Operation == "MapLinkedIssues")
                return (200, MapMemoryTests.Populated(call, ""));
            var n = Interlocked.Increment(ref reads);
            if (n == 3)
                allReading.TrySetResult();
            await allReading.Task.WaitAsync(TimeSpan.FromSeconds(30));
            return (200, MapMemoryTests.Populated(call, $"Writer {n}"));
        };
        var processes = new List<MapProcess>();
        var graphs = new List<string>();
        DateTimeOffset started, ended;
        try
        {
            for (var i = 0; i < 3; i++)
                processes.Add(await MapProcess.StartAsync(Env.Project));
            using var browser = new HttpClient(new HttpClientHandler { UseProxy = false }) { Timeout = TimeSpan.FromSeconds(60) };
            started = DateTimeOffset.UtcNow;
            var answers = await Task.WhenAll(processes.Select(p => browser.GetAsync(new Uri(p.Url, $"/api/graph?project={ProjectId}"))));
            ended = DateTimeOffset.UtcNow;
            foreach (var answer in answers)
            {
                Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
                graphs.Add(await answer.Content.ReadAsStringAsync());
            }
        }
        finally
        {
            foreach (var process in processes)
                process.Dispose();
        }

        Assert.Equal(3, reads);
        Assert.Single(Env.CacheFiles());
        var winner = await SavedInNewRun();
        var saved = SavedGraph(winner);
        Assert.Contains(graphs, graph => JsonNode.DeepEquals(JsonNode.Parse(graph), saved));
        var fetchedAt = winner.Json.GetProperty("snapshot").GetProperty("fetchedAt").GetDateTimeOffset();
        Assert.Equal(TimeSpan.Zero, fetchedAt.Offset);
        Assert.InRange(fetchedAt, started.AddSeconds(-1), ended.AddSeconds(1));
    }
}
