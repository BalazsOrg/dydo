namespace DynaDocs.Tests.Docs;

using Dytest.TestTags;

public sealed class ExplainsTests : IDisposable
{
    private const string Stale = "update it or state it still holds";
    private readonly DocsCase _docs = new();

    public ExplainsTests()
    {
        try
        {
            _docs.WriteFile("Services/Auth/Login.cs", "seed");
            _docs.WriteFile("Services/Auth/Nested/Keys.cs", "seed");
            _docs.WriteFile("Services/Other.cs", "seed");
            WriteDoc("Services/Auth/**");
            _docs.Write("guides/setup.md", DocsCase.Guide + "\n# Setup\n");
            _docs.Publish();
            _docs.Git("branch", "seed");
            _docs.Git("update-ref", "refs/remotes/origin/base", "HEAD");
            _docs.Git("symbolic-ref", "refs/remotes/origin/HEAD", "refs/remotes/origin/base");
        }
        catch
        {
            _docs.Dispose();
            throw;
        }
    }

    public void Dispose() => _docs.Dispose();

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("DR 072 rule 7 (a descriptive doc declares the code paths it explains in frontmatter; a declaration that names no path is an error)")]
    [Trait("Job", "contract: DR 072 rule 7 (a descriptive doc declares the code paths it explains in frontmatter; a declaration that names no path is an error)")]
    [InlineData("[]")]
    [InlineData("[Services/Auth/**,]")]
    [InlineData("[Services/Auth/**")]
    [InlineData("{path: Services/Auth/**}")]
    [InlineData("[Services/Auth/**, null]")]
    [InlineData("\n  - Services/Auth/**\n  - 42")]
    [InlineData("../Services/**")]
    [InlineData("/Services/**")]
    [InlineData("[Services/[Auth/**]")]
    public void AMalformedDeclaration_IsAnError(string declaration)
    {
        WriteDoc(declaration);

        var (_, output) = _docs.Expect(1, "check");

        Assert.Contains("explains", output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("DR 072 rule 7 (each declared path is code the doc explains, so a glob matching no file is an error)")]
    [Trait("Job", "contract: DR 072 rule 7 (each declared path is code the doc explains, so a glob matching no file is an error)")]
    [InlineData("[Services/Auth/**, Missing/**/*.cs]", "Missing/**/*.cs")]
    [InlineData("[Services/Auth/**, Services?Other.cs]", "Services?Other.cs")]
    [InlineData("Services/Gone/**", "Services/Gone/**")]
    public void AGlobMatchingNoFile_IsAnError(string declaration, string shown)
    {
        WriteDoc(declaration);

        var (_, output) = _docs.Expect(1, "check");

        Assert.Contains(shown, output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("DR 072 rule 7 (a scalar, a flow list, a block list, quoted or with a ./ prefix, each declares paths)")]
    [Trait("Job", "contract: DR 072 rule 7 (a scalar, a flow list, a block list, quoted or with a ./ prefix, each declares paths)")]
    [InlineData("Services/Auth/**")]
    [InlineData("'./Services/Auth/**/*.cs'")]
    [InlineData("[\"Services/Auth/*.cs\", 'Services/Auth/Nested/Keys.c?']")]
    [InlineData("\n  - 'Services/Auth/**/*.cs' # recursive\n  - Services/Other.cs")]
    public void AValidDeclaration_Passes(string declaration)
    {
        WriteDoc(declaration);

        var (_, output) = _docs.Expect(0, "check");

        Assert.DoesNotContain("explains", output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo-commands-core.md dydo check --base (a change to declared paths without the doc warns, naming doc and paths, exit unchanged; updating the doc clears it)")]
    [Trait("Job", "contract: dydo-commands-core.md dydo check --base (a change to declared paths without the doc warns, naming doc and paths, exit unchanged; updating the doc clears it)")]
    public void CheckBase_WarnsUntilTheDocIsUpdated()
    {
        _docs.WriteFile("Services/Auth/Login.cs", "changed");

        var (_, changed) = _docs.Expect(0, "check", "--base", "seed");
        File.AppendAllText(Doc, "\nStill holds.\n");
        var (_, updated) = _docs.Expect(0, "check", "--base", "seed");

        Assert.Contains("dydo/reference/auth.md", changed);
        Assert.Contains("Services/Auth/Login.cs", changed);
        Assert.Contains(Stale, changed);
        Assert.DoesNotContain(Stale, updated);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo-commands-core.md dydo check --base and dydo-commands-pr-ready.md dydo pr-ready --base (a base that cannot be compared warns of explains and does not block it; pr-ready's token-limit gate refuses it)")]
    [Trait("Job", "contract: dydo-commands-core.md dydo check --base and dydo-commands-pr-ready.md dydo pr-ready --base (a base that cannot be compared warns of explains and does not block it; pr-ready's token-limit gate refuses it, DYD-342)")]
    [InlineData("check", 0)]
    [InlineData("pr-ready", 1)]
    public void AMissingBase_WarnsWithoutBlocking(string command, int code)
    {
        const string missing = "refs/heads/missing-base";
        var (_, output) = _docs.Expect(code, command, "--base", missing);

        if (command == "pr-ready")
            Assert.Contains($"not ready: token-limit gate base '{missing}' does not resolve to a commit", output);
        Assert.Contains($"explains comparison unavailable against '{missing}'", output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo-commands-pr-ready.md dydo pr-ready (with no --base the comparison is against local origin/HEAD; a stale doc is named with its paths and readiness is unchanged)")]
    [Trait("Job", "contract: dydo-commands-pr-ready.md dydo pr-ready (with no --base the comparison is against local origin/HEAD; a stale doc is named with its paths and readiness is unchanged)")]
    public void PrReady_ByDefault_WarnsAgainstOriginHead()
    {
        _docs.WriteFile("Services/Auth/Login.cs", "changed");
        _docs.Push("change explained code");

        var (_, output) = _docs.Expect(0, "pr-ready");

        Assert.Contains("dydo/reference/auth.md", output);
        Assert.Contains("Services/Auth/Login.cs", output);
        Assert.Contains(Stale, output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo-commands-pr-ready.md dydo pr-ready --base (an explicit base replaces origin/HEAD)")]
    [Trait("Job", "contract: dydo-commands-pr-ready.md dydo pr-ready --base (an explicit base replaces origin/HEAD)")]
    public void AnExplicitBase_ReplacesTheDefault()
    {
        _docs.WriteFile("Services/Auth/Login.cs", "changed");
        _docs.Push("change explained code");
        _docs.Git("branch", "later");

        var (_, byDefault) = _docs.Expect(0, "pr-ready");
        var (_, explicitBase) = _docs.Expect(0, "pr-ready", "--base", "later");

        Assert.Contains(Stale, byDefault);
        Assert.DoesNotContain(Stale, explicitBase);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo-commands-core.md dydo check --base and dydo-commands-pr-ready.md dydo pr-ready --base (changes since the merge base with the ref, not the ref's own later commits)")]
    [Trait("Job", "contract: dydo-commands-core.md dydo check --base and dydo-commands-pr-ready.md dydo pr-ready --base (changes since the merge base with the ref, not the ref's own later commits)")]
    [InlineData("check")]
    [InlineData("pr-ready")]
    public void TheComparison_StartsAtTheMergeBase(string command)
    {
        _docs.Git("checkout", "-q", "-b", "side", "seed");
        _docs.WriteFile("Services/Auth/Nested/Keys.cs", "changed on side");
        _docs.Commit("side change");
        _docs.Git("checkout", "-q", "feature");
        _docs.WriteFile("Services/Auth/Login.cs", "changed");
        _docs.Push("change explained code");

        var (_, output) = _docs.Expect(0, command, "--base", "side");

        Assert.Contains("Services/Auth/Login.cs", output);
        Assert.DoesNotContain("Keys.cs", output);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo-commands-pr-ready.md dydo pr-ready --base (warns for every changed explained path, deleted and renamed ones too, naming the doc; readiness is unchanged)")]
    [Trait("Job", "contract: dydo-commands-pr-ready.md dydo pr-ready --base (warns for every changed explained path, deleted and renamed ones too, naming the doc; readiness is unchanged)")]
    public void PrReady_WarnsForEveryTouchedPath_WithoutBlocking()
    {
        _docs.Git("mv", "Services/Auth/Login.cs", "Services/Moved.cs");
        File.Delete(_docs.At("Services/Auth/Nested/Keys.cs"));
        _docs.Push("move and delete explained code");

        var (_, output) = _docs.Expect(0, "pr-ready", "--base", "seed");

        Assert.Contains("dydo/reference/auth.md", output);
        Assert.Contains("Services/Auth/Login.cs", output);
        Assert.Contains("Services/Auth/Nested/Keys.cs", output);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("dydo-commands-pr-ready.md dydo pr-ready (no warning when the doc changed with its code, or when the code it explains is untouched)")]
    [Trait("Job", "contract: dydo-commands-pr-ready.md dydo pr-ready (no warning when the doc changed with its code, or when the code it explains is untouched)")]
    [InlineData(true)]
    [InlineData(false)]
    public void PrReady_IsQuietWhenNothingExplainedIsStale(bool explained)
    {
        _docs.WriteFile(explained ? "Services/Auth/Login.cs" : "Services/Other.cs", "changed");
        if (explained) File.AppendAllText(Doc, "\nStill holds.\n");
        _docs.Push("change");

        var (_, output) = _docs.Expect(0, "pr-ready");

        Assert.DoesNotContain(Stale, output);
    }

    private string Doc => _docs.Doc("reference/auth.md");

    private void WriteDoc(string declaration) => _docs.Write("reference/auth.md",
        $"---\narea: reference\ntype: reference\nexplains: {declaration}\n---\n\n# Authentication\n\nThe login flow.\n");
}
