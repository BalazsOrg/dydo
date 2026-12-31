namespace DynaDocs.Tests.Integration.GuardHook;

using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardHookFixtureTests : IDisposable
{
    private const string Refusal = "sits above the temp folder; run the tests with a";

    private readonly string _scratch = FixtureRoot.CreateFolder("dydo-fixture-proof-");

    public void Dispose() => Directory.Delete(_scratch, recursive: true);

    [Theory]
    [Feature("dydo.guard"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Trap("a temp folder below a dydo.json, on its own path or its real one, got fixtures that dydo.json decided, or fixtures outside the temp folder")]
    [Trait("Job", "trap: DYD-1779 a temp folder below a dydo.json, on its own path or its real one, got fixtures that dydo.json decided, or fixtures outside the temp folder")]
    [InlineData("tmp", "tmp/dydo.json")]
    [InlineData("project/a/tmp", "project/dydo.json")]
    [InlineData("link", "foreign/dydo.json")]
    [InlineData("project/link", "project/dydo.json")]
    public void TempFolderBelowADydoJson_FailsSetupNamingIt(string temp, string config)
    {
        Folder("project/a/tmp");
        Folder("tmp");
        Folder("foreign/tmp");
        Folder("clean/tmp");
        File.WriteAllText(Scratch(config), "{}");
        Link("link", Scratch("foreign/tmp"));
        Link("project/link", Scratch("clean/tmp"));

        var refused = Assert.Throws<InvalidOperationException>(() => FixtureRoot.Resolve(Scratch(temp)));

        Assert.Contains($"a dydo.json at {Scratch(config)}", refused.Message);
        Assert.Contains(Refusal, refused.Message);
    }

    [Theory]
    [Feature("dydo.guard"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Trap("a temp folder that resolved to the filesystem root got every fixture allocated at the root")]
    [Trait("Job", "trap: DYD-1783 a temp folder that resolved to the filesystem root got every fixture allocated at the root")]
    [InlineData("the root itself", "")]
    [InlineData("a link to the root", "root-link")]
    [InlineData("a relative link climbing past the root", "climb")]
    public void TempFolderAtTheFilesystemRoot_FailsSetupNamingIt(string layout, string temp)
    {
        var root = Path.GetPathRoot(_scratch)!;
        Link("root-link", root);
        Link("climb", Path.Combine(Enumerable.Repeat("..", _scratch.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries).Length + 1).ToArray()));

        var refused = Assert.Throws<InvalidOperationException>(() => FixtureRoot.Resolve(temp == "" ? root : Scratch(temp)));

        Assert.True(refused.Message.Contains($"the temp folder resolves to the filesystem root {root}; run the tests with a")
            && refused.Message.EndsWith("that is a real folder"), $"{layout}: {refused.Message}");
    }

    [Theory]
    [Feature("dydo.guard"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Trap("fixtures were allocated on the temp folder's own path while dydo walked its real one")]
    [Trait("Job", "trap: DYD-1779 fixtures were allocated on the temp folder's own path while dydo walked its real one")]
    [InlineData("a linked last folder", "link")]
    [InlineData("a linked middle folder", "middle/tmp")]
    [InlineData("a relative link to a relative link", "hop")]
    [InlineData("a relative link up a level", "up/link")]
    public void CleanTempFolder_ResolvesToItsRealPath(string layout, string temp)
    {
        Folder("clean/tmp");
        Folder("up");
        Link("link", Scratch("clean/tmp"));
        Link("middle", Scratch("clean"));
        Link("hop", "step");
        Link("step", Path.Combine("clean", "tmp"));
        Link("up/link", Path.Combine("..", "clean", "tmp"));

        Assert.True(FixtureRoot.Resolve(Scratch(temp)) == Scratch("clean/tmp"), layout);
    }

    [Fact]
    [Feature("dydo.guard"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Trap("a case took its folders from the process temp folder, which an early restore had left pointing away from the fixture root")]
    [Trait("Job", "trap: DYD-1782 a case took its folders from the process temp folder, which an early restore had left pointing away from the fixture root")]
    public async Task Case_AllocatesUnderTheFixtureRoot_AndLeavesTheTempFolderAlone()
    {
        var decoy = Folder("decoy");
        var saved = Environment.GetEnvironmentVariable(TempVariable);
        Environment.SetEnvironmentVariable(TempVariable, decoy);
        try
        {
            using var proof = new ProofCase();
            await proof.InitializeAsync();
            try
            {
                Assert.Equal(FixtureRoot.Path, Path.GetDirectoryName(proof.Project));
                Assert.Equal(FixtureRoot.Path, Path.GetDirectoryName(Path.GetFullPath(proof.Scratch)));
                Assert.Equal(decoy, Environment.GetEnvironmentVariable(TempVariable));
            }
            finally
            {
                await proof.DisposeAsync();
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable(TempVariable, saved);
        }
    }

    [Fact]
    [Feature("dydo.guard"), UnitTest(needs: "proof that the test fixture works in isolation", notBuilt: "the product cannot inspect its test setup"), Trap("a backslash in a POSIX scratch path was rewritten, so the homes landed in a sibling tree and leaked")]
    [Trait("Job", "trap: DYD-1780 a backslash in a POSIX scratch path was rewritten, so the homes landed in a sibling tree and leaked")]
    public void HostScratch_IsTheFolderItAllocated_AndLeavesNothing()
    {
        var root = Folder("back\\slash");

        var host = new HostIsolation(root);
        Assert.StartsWith(root, Path.GetFullPath(host.Home));
        Assert.True(Directory.Exists(host.Home), host.Home);
        host.Dispose();

        Assert.Empty(Directory.GetFileSystemEntries(root));
    }

    private static string TempVariable => OperatingSystem.IsWindows() ? "TMP" : "TMPDIR";

    private string Scratch(string relative) => Path.GetFullPath(Path.Combine(_scratch, relative));

    private string Folder(string relative) => Directory.CreateDirectory(Scratch(relative)).FullName;

    private void Link(string relative, string target) => Directory.CreateSymbolicLink(Scratch(relative), target);

    private sealed class ProofCase : GuardHookCaseBase
    {
        public string Project => TestDir;

        public string Scratch => HostScratch;
    }
}
