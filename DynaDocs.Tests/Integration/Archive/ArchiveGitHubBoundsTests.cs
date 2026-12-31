namespace DynaDocs.Tests.Integration.Archive;

using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;
using Dytest.TestTags;

[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveGitHubBoundsTests : GitHubCaseBase
{
    private const int MiB = 1024 * 1024;

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (queries are bounded to 30 seconds; exhaustion refuses)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (queries are bounded to 30 seconds; exhaustion refuses)")]
    public async Task LookupPastThirtySeconds_KeepsTheTarget()
    {
        PublishedTopic();
        var clock = Stopwatch.StartNew();
        await WithHeldAnswerAsync(
            () => AssertRefusedAsync("a lookup that never answers", "archive", "branch", "topic"),
            run => run.WaitAsync(TimeSpan.FromSeconds(35)));
        Assert.NotNull(GitHub.Held("metadata", "first"));
        Assert.InRange(clock.Elapsed, TimeSpan.FromSeconds(25), TimeSpan.FromSeconds(35));
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (queries are bounded to 30 seconds: a slower answer inside them is read)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (queries are bounded to 30 seconds: a slower answer inside them is read)")]
    public async Task LookupAnsweredInsideThirtySeconds_IsRead()
    {
        PublishedTopic();
        await WithHeldAnswerAsync(() => AssertEligibleAsync("an answer after 25 seconds"), async run =>
        {
            await WaitUntilHeldAsync(run);
            await Task.Delay(TimeSpan.FromSeconds(25));
            Assert.False(run.IsCompleted, "the lookup ended before the held answer was released");
        });
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (queries are bounded to 8 MiB of response data per connection; exhaustion refuses)")]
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

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (queries are bounded to 8 MiB of response data: a response under it is read)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (queries are bounded to 8 MiB of response data: a response under it is read)")]
    public async Task ResponseUnderEightMiB_IsRead()
    {
        var tip = PublishedTopic();
        Padded("own", "first", tip, Last([]), 7 * MiB);

        await AssertEligibleAsync("a 7 MiB listing");
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (queries are bounded to 100 pages per connection; exhaustion refuses)")]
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

    private void Padded(string kind, string at, string tip, JsonObject page, int size)
    {
        var text = new StringBuilder(FakeGitHub.Listing(RepoId, Slug, "topic", tip, kind == "heads", page).ToJsonString()).Append('\n');
        var line = new string(' ', 1023) + "\n";
        while (text.Length < size)
            text.Append(line);
        GitHub.AnswerBytes(kind, at, Encoding.UTF8.GetBytes(text.ToString()));
    }

    private async Task WaitUntilHeldAsync(Task run)
    {
        var clock = Stopwatch.StartNew();
        while (GitHub.Held("metadata", "first") == null && clock.Elapsed < TimeSpan.FromSeconds(20) && !run.IsCompleted)
            await Task.Delay(50);
        Assert.NotNull(GitHub.Held("metadata", "first"));
    }

    private async Task WithHeldAnswerAsync(Func<Task> lookup, Func<Task, Task> observe)
    {
        GitHub.Block("metadata", "first");
        // QUIRK(Linux FIFO): keep the release queued even if the fake has yet to open its reader.
        using var fifo = new FileStream(Path.Combine(Host.Scratch, "gh", "metadata-first.fifo"),
            FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite, bufferSize: 1);
        var run = Task.Run(lookup);
        await Task.WhenAll(ReleaseAfterObservationAsync(), run);

        async Task ReleaseAfterObservationAsync()
        {
            try
            {
                await observe(run);
            }
            finally
            {
                fifo.Write("go\n"u8);
            }
        }
    }
}
