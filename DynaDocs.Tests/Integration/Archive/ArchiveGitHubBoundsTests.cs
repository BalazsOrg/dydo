namespace DynaDocs.Tests.Integration.Archive;

using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;

/// <summary>
/// The lookup's bounds (dydo/reference/dydo-commands-worktrees.md, dydo archive): queries are
/// bounded to 30 seconds, 8 MiB of response data and 100 pages per connection, and exhaustion
/// refuses. Each bound has a row past it, which refuses and keeps the target, and a row within it,
/// which is answered. The fake gh is held on a FIFO for the time rows: the case's PATH has no
/// sleep. A response's size is JSON whitespace, printed with shell builtins.
/// </summary>
[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveGitHubBoundsTests : GitHubCaseBase
{
    private const int MiB = 1024 * 1024;

    [Fact]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (queries are bounded to 30 seconds; exhaustion refuses)")]
    public async Task LookupPastThirtySeconds_KeepsTheTarget()
    {
        PublishedTopic();
        GitHub.Block("metadata", "first");
        var clock = Stopwatch.StartNew();
        try
        {
            // A run with no bound would wait forever; after 90 s the held gh is ended and the row fails.
            var run = Task.Run(() => AssertRefusedAsync("a lookup that never answers", "archive", "branch", "topic"));
            var first = await Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(90)));
            Assert.True(first == run, "the run was still waiting on gh after 90 s");
            await run;
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(45), $"the refusal took {clock.Elapsed}");
            Assert.NotNull(GitHub.Held("metadata", "first"));
        }
        finally
        {
            StopHeld();
        }
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (queries are bounded to 30 seconds: a slower answer inside them is read)")]
    public async Task LookupAnsweredInsideThirtySeconds_IsRead()
    {
        PublishedTopic();
        GitHub.Block("metadata", "first");
        var clock = Stopwatch.StartNew();
        try
        {
            // The lookup waits on gh synchronously, so the run gets its own thread while this one releases it.
            var run = Task.Run(() => AssertEligibleAsync("an answer after 20 seconds"));
            while (GitHub.Held("metadata", "first") == null && clock.Elapsed < TimeSpan.FromSeconds(20) && !run.IsCompleted)
                await Task.Delay(50);
            Assert.NotNull(GitHub.Held("metadata", "first"));
            var rest = TimeSpan.FromSeconds(20) - clock.Elapsed;
            if (rest > TimeSpan.Zero)
                await Task.Delay(rest);
            GitHub.Release("metadata", "first");

            await run;
            Assert.True(clock.Elapsed >= TimeSpan.FromSeconds(20), $"the answer came at {clock.Elapsed}");
        }
        finally
        {
            StopHeld();
        }
    }

    [Theory]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (queries are bounded to 8 MiB of response data per connection; exhaustion refuses)")]
    [InlineData("one page past 8 MiB")]
    [InlineData("two pages of one listing, together past 8 MiB")]
    public async Task ResponsePastEightMiB_KeepsTheTarget(string row)
    {
        var tip = PublishedTopic();
        if (row.StartsWith("one", StringComparison.Ordinal))
        {
            Padded("own", "first", tip, Last([]), (8 * MiB) + 1024);
        }
        else
        {
            Padded("own", "first", tip, FakeGitHub.Page([Pull("PR_1", "work-1", "main")], 2, "c1", hasNext: true), 5 * MiB);
            Padded("own", "c1", tip, FakeGitHub.Page([Pull("PR_2", "work-2", "main")], 2, "c2", hasNext: false), 5 * MiB);
        }

        await AssertRefusedAsync(row, "archive", "branch", "topic");
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (queries are bounded to 8 MiB of response data: a response under it is read)")]
    public async Task ResponseUnderEightMiB_IsRead()
    {
        var tip = PublishedTopic();
        Padded("own", "first", tip, Last([]), 7 * MiB);

        await AssertEligibleAsync("a 7 MiB listing");
    }

    [Theory]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (queries are bounded to 100 pages per connection; exhaustion refuses)")]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public async Task Listing_IsReadToOneHundredPages_AndRefusedPastThem(int pages, bool eligible)
    {
        var tip = PublishedTopic();
        for (var page = 1; page <= pages; page++)
            Own(tip, FakeGitHub.Page([Pull($"PR_{page}", $"work-{page}", "main")], pages, $"c{page}", hasNext: page < pages), page == 1 ? "first" : $"c{page - 1}");

        if (eligible)
            await AssertEligibleAsync($"{pages} pages");
        else
            await AssertRefusedAsync($"{pages} pages", "archive", "branch", "topic");
        Assert.Contains(GitHub.Calls(), call => call.Contains($"endCursor=c{Math.Min(pages, 100) - 1}"));
    }

    /// <summary>An own-listing answer followed by JSON whitespace until it is at least <paramref name="size"/> bytes.</summary>
    private void Padded(string kind, string at, string tip, JsonObject page, int size)
    {
        var text = new StringBuilder(FakeGitHub.Listing(RepoId, Slug, "topic", tip, kind == "heads", page).ToJsonString()).Append('\n');
        var line = new string(' ', 1023) + "\n";
        while (text.Length < size)
            text.Append(line);
        GitHub.AnswerBytes(kind, at, Encoding.UTF8.GetBytes(text.ToString()));
    }

    // A held call the run left behind is the case's own fake gh, waiting on its FIFO; end it.
    private void StopHeld()
    {
        if (GitHub.Held("metadata", "first") is not { } pid)
            return;
        try
        {
            using var process = Process.GetProcessById(pid);
            var command = File.ReadAllText($"/proc/{pid}/cmdline");
            if (command.Contains(Host.Bin, StringComparison.Ordinal))
                process.Kill();
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or InvalidOperationException)
        {
            // Already gone.
        }
    }
}
