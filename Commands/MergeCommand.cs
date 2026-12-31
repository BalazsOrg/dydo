namespace DynaDocs.Commands;

using System.CommandLine;
using DynaDocs.Services;
using DynaDocs.Services.Merge;
using DynaDocs.Utils;

public static class MergeCommand
{
    public static Command Create() => Create(new MergeSources(host => new GhApi(host)));

    internal static Command Create(MergeSources sources)
    {
        var prArgument = new Argument<int>("pr-number") { Description = "The pull request to merge" };
        var headOption = new Option<string?>("--match-head-commit")
        {
            Description = "Required: the full 40-character SHA of the PR head, the commit the reviewer passed or a later one that adds only clean syncs; it is what merges"
        };
        var baseOption = new Option<string?>("--match-base-commit")
        {
            Description = "Required: the full 40-character SHA of the target branch tip you pinned; the PR's base branch must be "
                + "at it, or nothing merges. It only refuses; it never selects the target"
        };
        var dryRunOption = new Option<bool>("--dry-run") { Description = "Check eligibility and stop before choosing how to write the merge" };

        var command = new Command("merge",
            "Merge a reviewed PR into its feature/* branch, or a two-way one into master or main as the default branch, with a merge commit");
        command.Arguments.Add(prArgument);
        command.Options.Add(headOption);
        command.Options.Add(baseOption);
        command.Options.Add(dryRunOption);
        command.SetAction(parseResult => NetworkGate.Refuses("merge") ? ExitCodes.ToolError : PullRequestMerge.Run(Environment.CurrentDirectory,
            new MergeRequest(parseResult.GetValue(prArgument), parseResult.GetValue(headOption), parseResult.GetValue(baseOption), parseResult.GetValue(dryRunOption)),
            sources));
        return command;
    }
}
