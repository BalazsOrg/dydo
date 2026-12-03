namespace DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// The fixtures every guard case stands on, proved where a runner cannot show them: the area's rows
/// run under one temp folder, so a temp folder that would let a foreign dydo.json decide a row, a
/// setup that throws, or a legal path character each needs its own layout. Each layout is built
/// here, under a scratch folder of the clean root.
/// </summary>
[Collection("Integration")]
public sealed class GuardHookFixtureTests : IDisposable
{
    private const string Refusal = "sits above the temp folder; run the tests with a";

    private readonly string _scratch = FixtureRoot.CreateFolder("dydo-fixture-proof-");

    public void Dispose() => Directory.Delete(_scratch, recursive: true);

    // dydo walks up from the real working directory off Windows and from the path as set on
    // Windows, so a dydo.json on either walk would decide the rows. link is foreign/tmp, and
    // project/link is clean/tmp.
    [Theory]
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
    [Trait("Job", "trap: DYD-1779 fixtures were allocated on the temp folder's own path while dydo walked its real one")]
    [InlineData("no link", "clean/tmp")]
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
    [Trait("Job", "trap: DYD-1779 a setup that threw left TMPDIR pointing at the fixture root")]
    public void FailedSetup_LeavesTheProcessAsItWas()
    {
        File.WriteAllText(Scratch("a-file"), "");
        var before = ProcessState();

        using (FixtureRoot.RedirectedTo(Scratch("a-file/temp")))
            Assert.ThrowsAny<IOException>(() => new ProofCase());

        Assert.Equal(before, ProcessState());
        Assert.Equal("a-file", Path.GetFileName(Assert.Single(Directory.GetFileSystemEntries(_scratch))));
    }

    [Fact]
    [Trait("Job", "trap: DYD-1779 a setup that threw left TMPDIR pointing at the fixture root")]
    public void SucceededSetup_RestoresTheTempFolderBeforeTheCaseRuns()
    {
        var root = Folder("root");
        var before = ProcessState()[0];

        using (FixtureRoot.RedirectedTo(root))
        {
            using var proof = new ProofCase();
            Assert.Equal(before, ProcessState()[0]);
            Assert.Equal(root, Path.GetDirectoryName(proof.Project));
        }
    }

    [Fact]
    [Trait("Job", "trap: DYD-1780 a backslash in a POSIX scratch path was rewritten, so the homes landed in a sibling tree and leaked")]
    public void HostScratch_IsTheFolderItAllocated_AndLeavesNothing()
    {
        var root = Folder("back\\slash");

        using (FixtureRoot.RedirectedTo(root))
        {
            var host = new HostIsolation();
            Assert.StartsWith(root, Path.GetFullPath(host.Home));
            Assert.True(Directory.Exists(host.Home), host.Home);
            host.Dispose();
        }

        Assert.Empty(Directory.GetFileSystemEntries(root));
    }

    /// <summary>The temp variable, the variables a case sets, and the working directory.</summary>
    private static string?[] ProcessState() =>
    [
        Environment.GetEnvironmentVariable(OperatingSystem.IsWindows() ? "TMP" : "TMPDIR"),
        .. new[] { "HOME", "CLAUDE_CONFIG_DIR", "CODEX_HOME", "XDG_CONFIG_HOME", "GH_REPO", "DYDO_WINDOW" }.Select(Environment.GetEnvironmentVariable),
        Environment.CurrentDirectory,
    ];

    private string Scratch(string relative) => Path.GetFullPath(Path.Combine(_scratch, relative));

    private string Folder(string relative) => Directory.CreateDirectory(Scratch(relative)).FullName;

    private void Link(string relative, string target) => Directory.CreateSymbolicLink(Scratch(relative), target);

    private sealed class ProofCase : GuardHookCaseBase
    {
        public string Project => TestDir;
    }
}
