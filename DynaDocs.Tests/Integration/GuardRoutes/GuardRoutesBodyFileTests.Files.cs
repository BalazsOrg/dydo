namespace DynaDocs.Tests.Integration.GuardRoutes;

using System.Text;
using System.Text.Json.Nodes;
using Dytest.TestTags;
using static DynaDocs.Tests.Integration.PushedRepository;

public sealed partial class GuardRoutesBodyFileTests
{
    // ---- R27: the file checks ----

    // Each row writes or links the file at dydo/agents/body.md unless it names another, then the call reads it.
    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md the file must be a regular file inside the call directory's git work tree after every link resolves (GIT_DIR and GIT_WORK_TREE ignored), not off-limits, at most 256 KiB and valid UTF-8, and no link on its path may point through ., .. or an empty name; the guard only reads it; trap: a body file read through a link or past the cap cleared the warning")]
    [Trait("Job", "contract: guard-system-nudges.md the file must be a regular file inside the call directory's git work tree after every link resolves (GIT_DIR and GIT_WORK_TREE ignored), not off-limits, at most 256 KiB and valid UTF-8, and no link on its path may point through ., .. or an empty name; the guard only reads it; trap: DYD-639 a body file read through a link or past the cap cleared the warning")]
    [InlineData("in the tree", Outcome.Allowed)]
    [InlineData("relative to the tool's cwd", Outcome.Allowed)]
    [InlineData("relative to the tool's cwd, from the worker lane", Outcome.Allowed)]
    [InlineData("a link in the tree", Outcome.Allowed)]
    [InlineData("a directory link in the tree", Outcome.Allowed)]
    [InlineData("an absolute link in the tree", Outcome.Allowed)]
    [InlineData("at the cap", Outcome.Allowed)]
    [InlineData("multibyte UTF-8", Outcome.Allowed)]
    [InlineData("exported GIT_DIR and GIT_WORK_TREE, in the tree", Outcome.Allowed)]
    [InlineData("one byte over the cap", Outcome.Warned)]
    [InlineData("invalid UTF-8", Outcome.Warned)]
    [InlineData("off-limits", Outcome.Warned)]
    [InlineData("a link to an off-limits file", Outcome.Warned)]
    [InlineData("an off-limits name linked to a readable file", Outcome.Warned)]
    [InlineData("a link loop", Outcome.Warned)]
    [InlineData("a link through ..", Outcome.Warned)]
    [InlineData("a link through .", Outcome.Warned)]
    [InlineData("a link through an empty name", Outcome.Warned)]
    [InlineData("in a nested repository", Outcome.Warned)]
    [InlineData("in .git", Outcome.Warned)]
    [InlineData("exported GIT_DIR and GIT_WORK_TREE, outside the tree", Outcome.Warned)]
    public async Task BodyFile_MustBeAReadableFileInTheCallDirectorysTree(string form, Outcome outcome)
    {
        await Checkout();
        var body = Path.Combine(Agents, "body.md");
        var command = "gh pr create -F dydo/agents/body.md";
        var (lane, toolCwd) = ("bash", (string?)null);
        var saved = new[] { "GIT_DIR", "GIT_WORK_TREE" }.ToDictionary(name => name, Environment.GetEnvironmentVariable);
        try
        {
            switch (form)
            {
                case "in the tree": File.WriteAllText(body, ReviewedBody); break;
                case "relative to the tool's cwd":
                    (command, toolCwd) = ("gh pr create -F body.md", Path.Combine(Agents, "sub"));
                    body = Path.Combine(Agents, "sub", "body.md");
                    break;
                case "relative to the tool's cwd, from the worker lane":
                    (lane, command, toolCwd) = ("worker", "gh pr create -F body.md", Path.Combine(Agents, "sub"));
                    body = Path.Combine(Agents, "sub", "body.md");
                    break;
                case "a link in the tree": File.CreateSymbolicLink(body, "reviewed.md"); break;
                case "a directory link in the tree":
                    DirectoryLinks.Create(Path.Combine(Agents, "linked"), Path.Combine(Agents, "sub"));
                    (command, body) = ("gh pr create -F dydo/agents/linked/body.md", Path.Combine(Agents, "sub", "body.md"));
                    break;
                case "an absolute link in the tree": File.CreateSymbolicLink(body, Path.Combine(Agents, "reviewed.md")); break;
                case "at the cap": File.WriteAllText(body, ReviewedBody.PadRight(Cap, 'x')); break;
                case "multibyte UTF-8": File.WriteAllText(body, "DYD-1 – ő\n\n## Independent review\n\nPASS – rubric/type: code\n"); break;
                case "one byte over the cap": File.WriteAllText(body, ReviewedBody.PadRight(Cap + 1, 'x')); break;
                case "invalid UTF-8": File.WriteAllBytes(body, [.. Encoding.UTF8.GetBytes(ReviewedBody), 0xC3, 0x28]); break;
                case "off-limits": (command, body) = ("gh pr create -F dydo/agents/secrets.json", Path.Combine(Agents, "secrets.json")); break;
                case "a link to an off-limits file": File.CreateSymbolicLink(body, "secrets.json"); break;
                case "an off-limits name linked to a readable file":
                    DirectoryLinks.Create(Path.Combine(Agents, "secrets"), Path.Combine(Agents, "sub"));
                    (command, body) = ("gh pr create -F dydo/agents/secrets/body.md", Path.Combine(Agents, "sub", "body.md"));
                    break;
                case "a link loop":
                    File.CreateSymbolicLink(body, "loop.md");
                    File.CreateSymbolicLink(Path.Combine(Agents, "loop.md"), "body.md");
                    break;
                case "a link through ..": File.CreateSymbolicLink(body, "../agents/reviewed.md"); break;
                case "a link through .": File.CreateSymbolicLink(body, "./reviewed.md"); break;
                case "a link through an empty name": File.CreateSymbolicLink(body, "sub//body.md"); break;
                case "in a nested repository":
                    var nested = Path.Combine(TestDir, "nested");
                    Create(nested, Path.Combine(TestDir, "nested-origin.git"));
                    File.WriteAllText(Path.Combine(nested, "body.md"), ReviewedBody);
                    (command, body) = ("gh pr create -F nested/body.md", Path.Combine(nested, "body.md"));
                    File.AppendAllText(Path.Combine(TestDir, ".gitignore"), "/nested-origin.git/\n");
                    Commit(TestDir, "ignore the nested origin");
                    Git(TestDir, "push", "-q", "origin", "feature");
                    break;
                case "in .git":
                    body = Path.Combine(TestDir, ".git", "body.md");
                    File.WriteAllText(body, ReviewedBody);
                    command = "gh pr create -F .git/body.md";
                    break;
                default:
                    // A foreign checkout whose work tree holds the outside file, exported as git's own.
                    var foreign = Path.Combine(HostScratch, "foreign");
                    Create(foreign, Path.Combine(HostScratch, "foreign-origin.git"));
                    File.WriteAllText(Path.Combine(foreign, "body.md"), ReviewedBody);
                    if (form.EndsWith("in the tree", StringComparison.Ordinal))
                        File.WriteAllText(body, ReviewedBody);
                    else
                        (command, body) = ($"gh pr create -F {Path.Combine(foreign, "body.md")}", Path.Combine(foreign, "body.md"));
                    Environment.SetEnvironmentVariable("GIT_DIR", Path.Combine(foreign, ".git"));
                    Environment.SetEnvironmentVariable("GIT_WORK_TREE", foreign);
                    break;
            }
            Assert.Empty(GitStatus());
            var (bytes, written) = Snapshot(body);

            await AssertOutcome(outcome, lane, command, toolCwd);

            Assert.Equal(bytes, Snapshot(body).Bytes);
            Assert.Equal(written, Snapshot(body).Written);
        }
        finally
        {
            foreach (var (name, value) in saved)
                Environment.SetEnvironmentVariable(name, value);
        }
    }

    // The tree check git runs, without the case's exported GIT_* variables.
    private string GitStatus()
    {
        var (dir, tree) = (Environment.GetEnvironmentVariable("GIT_DIR"), Environment.GetEnvironmentVariable("GIT_WORK_TREE"));
        Environment.SetEnvironmentVariable("GIT_DIR", null);
        Environment.SetEnvironmentVariable("GIT_WORK_TREE", null);
        try { return Git(TestDir, "status", "--porcelain").Text.Trim(); }
        finally
        {
            Environment.SetEnvironmentVariable("GIT_DIR", dir);
            Environment.SetEnvironmentVariable("GIT_WORK_TREE", tree);
        }
    }

    private static (byte[]? Bytes, DateTime? Written) Snapshot(string path) =>
        File.Exists(path) && !IsLoop(path) ? (File.ReadAllBytes(path), File.GetLastWriteTimeUtc(path)) : (null, null);

    private static bool IsLoop(string path)
    {
        try { _ = File.ReadAllBytes(path); return false; }
        catch (IOException) { return true; }
    }

    // ---- R28: any other body file keeps the warning ----

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md any other body file keeps the warning, with no error: missing, a directory, - for stdin, an expansion, outside the tree or linked out of it, over size, or a call directory outside git; trap: a body file the guard may not follow cleared the warning")]
    [Trait("Job", "contract: guard-system-nudges.md any other body file keeps the warning, with no error: missing, a directory, - for stdin, an expansion, outside the tree or linked out of it, over size, or a call directory outside git; trap: DYD-639 a body file the guard may not follow cleared the warning")]
    [InlineData("missing", "bash")]
    [InlineData("missing", "worker")]
    [InlineData("a directory", "bash")]
    [InlineData("a directory", "worker")]
    [InlineData("- for stdin", "bash")]
    [InlineData("- for stdin", "worker")]
    [InlineData("$(...)", "bash")]
    [InlineData("$VAR", "bash")]
    [InlineData("~", "worker")]
    [InlineData("outside, absolute", "bash")]
    [InlineData("outside, absolute", "worker")]
    [InlineData("outside, relative", "bash")]
    [InlineData("linked out", "bash")]
    [InlineData("linked out", "worker")]
    [InlineData("a directory linked out", "bash")]
    [InlineData("over size", "bash")]
    [InlineData("over size", "worker")]
    [InlineData("outside git", "bash")]
    [InlineData("outside git", "worker")]
    public async Task AnyOtherBodyFile_KeepsTheWarning(string form, string lane)
    {
        string? toolCwd = null;
        if (form == "outside git")
        {
            await InitProjectAsync("none");
            // The body-file read asks git with no GIT_* variable, so no ceiling can bound it: the temp
            // folder must sit outside any checkout for this row to be outside git.
            Assert.False(DynaDocs.Services.GitRunner.RunIsolated(TestDir, new Dictionary<string, string>(), "rev-parse", "--is-inside-work-tree").Ok,
                "the temp folder sits inside a git checkout; run the tests with a TMPDIR outside any checkout");
            Directory.CreateDirectory(Agents);
            File.WriteAllText(Path.Combine(Agents, "reviewed.md"), ReviewedBody);
        }
        else
        {
            await Checkout();
        }
        var outside = Path.Combine(HostScratch, "body.md");
        var command = form switch
        {
            "missing" => "gh pr create -F dydo/agents/missing.md",
            "a directory" => "gh pr create -F dydo/agents/sub",
            "- for stdin" => "gh pr create -F -",
            "$(...)" => "gh pr create -F \"dydo/agents/reviewed.md$(printf .plain)\"",
            "$VAR" => "gh pr create -F dydo/agents/reviewed.md$SUFFIX",
            "~" => "gh pr create -F ~/body.md",
            "outside, absolute" => $"gh pr create -F {outside}",
            "outside, relative" => "gh pr create -F " + Path.GetRelativePath(TestDir, outside).Replace('\\', '/'),
            "linked out" or "over size" => "gh pr create -F dydo/agents/body.md",
            "a directory linked out" => "gh pr create -F dydo/agents/out/body.md",
            _ => "gh pr create -F dydo/agents/reviewed.md",
        };
        switch (form)
        {
            case "- for stdin" or "~": toolCwd = Agents; break;
            case "linked out": File.CreateSymbolicLink(Path.Combine(Agents, "body.md"), outside); break;
            case "a directory linked out": DirectoryLinks.Create(Path.Combine(Agents, "out"), HostScratch); break;
            case "over size": File.WriteAllText(Path.Combine(Agents, "body.md"), ReviewedBody + new string('x', Cap)); break;
        }
        if (form == "$(...)")
            File.WriteAllText(Path.Combine(Agents, "reviewed.md.plain"), PlainBody);

        await AssertOutcome(Outcome.Warned, lane, command, toolCwd);
    }

    // ---- R29: a dydo.json copy of the nudge ----

    public static TheoryData<string, string, Outcome> Copies => new()
    {
        { "older warn", "gh pr create -F dydo/agents/reviewed.md", Outcome.Allowed },
        { "older warn", "gh pr create -F dydo/agents/plain.md", Outcome.Warned },
        { "older warn", "FOO=1 gh pr create --fill", Outcome.Warned },
        { "older warn", "env -i gh pr create --fill", Outcome.Warned },
        { "older warn, worker", "FOO=1 gh pr create --fill", Outcome.Warned },
        { "older block", "gh pr create -F dydo/agents/reviewed.md", Outcome.Allowed },
        { "older block", "FOO=1 gh pr create --fill", Outcome.Refused },
        { "older block", "gh pr create -F dydo/agents/plain.md", Outcome.Refused },
        { "older block, worker", "gh pr create -F dydo/agents/reviewed.md", Outcome.Allowed },
        { "current warn and older block", "gh pr create --fill", Outcome.Refused },
        { "current warn and older block", "FOO=1 gh pr create --fill", Outcome.Refused },
        { "current warn and older block", "gh pr create -F dydo/agents/reviewed.md", Outcome.Allowed },
        { "older block and current warn", "gh pr create --fill", Outcome.Refused },
        { "current block and older warn", "gh pr create --fill", Outcome.Refused },
        { "older warn and current block", "gh pr create --fill", Outcome.Refused },
        { "older notice and current warn", "gh pr create --fill", Outcome.Warned },
        { "current warn and older notice", "FOO=1 gh pr create --fill", Outcome.Warned },
        // A nudge of another pattern is no copy: it reads the command alone, never the body file.
        { "custom block", "gh pr create -F dydo/agents/reviewed.md", Outcome.Refused },
    };

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md a dydo.json copy of the review-block nudge holding its older pattern is read with the current one, body file included; with both copies the stricter stays; trap: a dydo.json copy holding the older pattern missed prefixed calls, and Round 1 N1 a blocking older copy was dropped")]
    [Trait("Job", "contract: guard-system-nudges.md a dydo.json copy of the review-block nudge holding its older pattern is read with the current one, body file included; with both copies the stricter stays; trap: DYD-736 a dydo.json copy holding the older pattern missed prefixed calls, and Round 1 N1 a blocking older copy was dropped")]
    [MemberData(nameof(Copies))]
    public async Task DydoJsonCopy_IsReadWithTheCurrentPattern(string copies, string command, Outcome outcome)
    {
        await Checkout();
        // Each copy is "<pattern> <severity>": older, current, or a custom pattern that is no copy.
        WriteNudges([.. copies.Split(',')[0].Split(" and ").Select(copy => copy.Split(' ') switch
        {
            ["older", var severity] => (OlderPattern, severity),
            ["current", var severity] => (CurrentPattern, severity),
            [_, var severity] => (@"gh\s+pr\s+create\b(?![\s\S]*Independent review)", severity),
            _ => throw new ArgumentException(copy),
        })]);

        await AssertOutcome(outcome, copies.EndsWith("worker", StringComparison.Ordinal) ? "worker" : "bash", command);
    }

    // Replaces dydo.json's nudges with the given review-block copies, then commits and pushes it, so the tree stays ready.
    private void WriteNudges(params (string Pattern, string Severity)[] nudges)
    {
        var config = JsonNode.Parse(ReadFile("dydo.json"))!.AsObject();
        config["nudges"] = new JsonArray([.. nudges.Select(nudge => (JsonNode)new JsonObject
        {
            ["pattern"] = nudge.Pattern,
            ["message"] = "This PR carries no review block. Add the independent review under an 'Independent review' heading.",
            ["severity"] = nudge.Severity,
        })]);
        WriteFile("dydo.json", config.ToJsonString());
        Commit(TestDir, "nudges");
        Git(TestDir, "push", "-q", "origin", "feature");
    }
}
