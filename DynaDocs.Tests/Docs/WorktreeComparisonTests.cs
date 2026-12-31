namespace DynaDocs.Tests.Docs;

using Dytest.TestTags;

public sealed class WorktreeComparisonTests
{
    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("when a linked tree inherited its docs, explains compared the parent branch")]
    [InlineData("check")]
    [InlineData("check --root")]
    [InlineData("pr-ready")]
    [Trait("Job", "trap: DYD-5426 when a linked tree inherited its docs, explains compared the parent branch")]
    public void InheritedDocs_AreComparedOnTheRequestedBranch(string command)
    {
        using var docs = new DocsCase();
        docs.WriteFile(".gitignore", "/dydo.json\n/dydo/\n/side/\n");
        docs.WriteFile("source/linked.cs", "seed");
        docs.WriteFile("source/parent.cs", "seed");
        docs.Write("guides/page.md", "---\narea: guides\ntype: guide\nexplains: source/*.cs\n---\n\n# Page\n");
        docs.Publish();
        docs.Git("branch", "seed");
        docs.Git("worktree", "add", "-q", "-b", "side", "side");
        var side = docs.At("side");
        docs.WriteFile("side/source/linked.cs", "changed");
        docs.GitIn(side, "commit", "-am", "change in linked checkout");
        docs.GitIn(side, "push", "-u", "origin", "side");
        docs.WriteFile("source/parent.cs", "changed");
        docs.Push("change in parent");

        if (command == "check") Environment.CurrentDirectory = side;
        var (_, output) = command switch
        {
            "check" => docs.Expect(0, "check", "--base", "seed"),
            "check --root" => docs.Expect(0, "check", "--root", docs.At("side/source/linked.cs"), "--base", "seed"),
            _ => docs.Expect(0, "pr-ready", side, "--base", "seed")
        };

        Assert.Contains("dydo/guides/page.md explains touched paths: source/linked.cs", output);
        Assert.DoesNotContain("source/parent.cs", output);
    }
}
