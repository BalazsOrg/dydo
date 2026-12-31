namespace DynaDocs.Tests.Integration.GuardRoutes;

using Dytest.TestTags;
using static DynaDocs.Tests.Integration.PushedRepository;

public sealed partial class GuardRoutesPushFolderTests
{
    private static readonly string[] Strings = ["bash -c \"{0}\"", "eval \"{0}\"", "timeout 5 sh -c \"{0}\""];

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a substitution among the words of a merge or a push, or as an env option's value, hid a route the guard had always refused")]
    [Trait("Job", "trap: DYD-4377 a substitution among the words of a merge or a push, or as an env option's value, hid a route the guard had always refused")]
    [InlineData("echo $HOME; gh pr $(true) merge 5")]
    [InlineData("echo $HOME; gh pr`true` merge 5")]
    [InlineData("env -C '$HOME/clone' gh $(true) pr merge 5")]
    [InlineData("echo $HOME; gh api `true` repos/o/r/pulls/5/merge -X PUT")]
    [InlineData("echo $HOME; gh repo $(true) edit --default-branch x")]
    [InlineData("echo $HOME; git push origin main`true`")]
    [InlineData("env -iC $(pwd) gh pr merge 5")]
    [InlineData("env -vu `echo FOO` gh pr merge 5")]
    [InlineData("env --chd `pwd` git push origin main")]
    [InlineData("env -C `pwd` git push origin main")]
    public async Task ARouteThatNeedsNoFolder_IsSeenPastASubstitution(string script)
    {
        await Repositories("feature");

        foreach (var line in Strings.Select(shell => string.Format(shell, script)))
            Assert.Contains("dydo merge", (await GuardWithStdinAsync(Payload(ClaudeBash, line, TestDir))).AssertPreToolUseDenied());
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a substitution among a push's words, or as an env option's value, hid a push from a checkout on the default branch that the guard had always refused")]
    [Trait("Job", "trap: DYD-4377 a substitution among a push's words, or as an env option's value, hid a push from a checkout on the default branch that the guard had always refused")]
    [InlineData("echo $HOME; git push $(true) origin")]
    [InlineData("cd $PWD && git push `git config --get x.y` origin")]
    [InlineData("echo $HOME; git push`true`")]
    [InlineData("echo $HOME; git `true` -c 'a.b=x;y' push")]
    [InlineData("env -vu `echo FOO` git push")]
    [InlineData("env -vC `pwd` git push")]
    [InlineData("env -vu `echo FOO` git push $(true) origin")]
    [InlineData("env -vC `pwd` git push $(true) origin")]
    [InlineData("env -C '$PWD' git push $(true) origin")]
    [InlineData("env -C ~ git status; git push")]
    [InlineData("env -C ~ sh -c 'cd clone && git push'")]
    [InlineData("env -C ~/missing git push; git push")]
    public async Task APushFromTheCallsFolder_IsSeenPastASubstitution(string script)
    {
        await Repositories("main");

        foreach (var line in Strings.Select(shell => string.Format(shell, script)))
            await AssertAnswers(line, refused: true, [ClaudeBash, Codex], cwd: Clone);
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("env -C in a line made the guard drop a refusal it had always given, though a push of that line still ran on the default branch")]
    [Trait("Job", "trap: DYD-4544 env -C in a line made the guard drop a refusal it had always given, though a push of that line still ran on the default branch")]
    [InlineData("env -C '{project}' bash -c \"env --chdir=`echo {clone}` git push\"")]
    [InlineData("env -C '{project}' git push; git push")]
    [InlineData("env -C /proc/self/cwd git push")]
    [InlineData("env --chdir=/proc/self/cwd git push origin HEAD")]
    [InlineData("env -C '{project}'\ngit push")]
    [InlineData("env -C '{project}' bash -c 'cd {clone} && git push'")]
    [InlineData("env -C '{project}' sh -c 'git switch main && git push'")]
    [InlineData("env -C '{project}' git --git-dir={clone}/.git push")]
    [InlineData("HOME={clone}/.. ; env -C $HOME/clone git push")]
    [InlineData("echo '{clone}' | xargs -I% env -C % git push")]
    public async Task ALineThatEnvSeemsToMove_KeepsItsRefusal(string line)
    {
        await Repositories("main");
        var call = line.Replace("{clone}", Clone.Replace('\\', '/'), StringComparison.Ordinal).Replace("{project}", TestDir.Replace('\\', '/'), StringComparison.Ordinal);

        await AssertAnswers(call, refused: true, [ClaudeBash, Codex], cwd: Clone);
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a substitution that was a runner's or an option's value swallowed the word after it, so the push was not seen")]
    [Trait("Job", "trap: DYD-4377 a substitution that was a runner's or an option's value swallowed the word after it, so the push was not seen")]
    [InlineData("timeout $(echo 5) git -C '$HOME/clone' push")]
    [InlineData("nice -n `echo 5` git -C '$HOME/clone' push")]
    [InlineData("timeout $(echo 5) env $(true) -C '$HOME/clone' `true` git `true` push `true`")]
    [InlineData("git -C '$HOME/clone' -c `echo a.b=c` push")]
    [InlineData("env -C '$HOME/clone' -a `echo zz` git push")]
    public async Task APushInItsFolder_IsSeenPastAnOptionsSubstitution(string script)
    {
        await Repositories("main");
        foreach (var line in Strings.Select(shell => string.Format(shell, script)))
            await AssertAnswers(line, refused: true, [ClaudeBash, Codex]);

        Git(Clone, "checkout", "-q", "feature");
        foreach (var line in Strings.Select(shell => string.Format(shell, script)))
            await AssertAnswers(line, refused: false, [ClaudeBash, Codex]);
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("an honest push in a command string was judged in the folder left of its substitution, or by a branch name read as the remote")]
    [Trait("Job", "trap: DYD-4489 an honest push in a command string was judged in the folder left of its substitution, or by a branch name read as the remote")]
    [InlineData("git -C ~/clone/`echo sub` push")]
    [InlineData("env -C ~/clone/$(echo sub) git push")]
    [InlineData("git -C '$HOME/clone' push `echo origin` push-x")]
    [InlineData("git -C ~/clone push origin `echo feature`")]
    public async Task AnHonestPushWithASubstitution_Passes(string script)
    {
        await Repositories("main");

        foreach (var line in Strings.Select(shell => string.Format(shell, script)))
            await AssertAnswers(line, refused: false, [ClaudeBash, Codex]);
    }

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("env -C=DIR and env -f FILE, which uutils' env takes, hid the push or the merge behind them")]
    [Trait("Job", "trap: DYD-4377 env -C=DIR and env -f FILE, which uutils' env takes, hid the push or the merge behind them")]
    [InlineData("env -C='{clone}' git push")]
    [InlineData("env -vC='{clone}' git push")]
    [InlineData("env -f /dev/null -C '{clone}' git push")]
    [InlineData("env --file=/dev/null --chdir='{clone}' git push")]
    public async Task UutilsSpellingsOfEnv_AreFollowed(string line)
    {
        await Repositories("main");
        var call = line.Replace("{clone}", Clone, StringComparison.Ordinal);
        await AssertAnswers(call, refused: true, [ClaudeBash, Codex]);

        Git(Clone, "checkout", "-q", "feature");
        await AssertAnswers(call, refused: false, [ClaudeBash, Codex]);
        Assert.Contains("dydo merge", (await GuardWithStdinAsync(Payload(ClaudeBash, "env -f /dev/null gh pr merge 5", TestDir))).AssertPreToolUseDenied());
    }
}
