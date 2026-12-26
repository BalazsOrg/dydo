namespace DynaDocs.Tests.Statechart;

using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using DynaDocs.Services.Statechart;
using DynaDocs.Tests.EndToEnd;
using static StatechartRows;

/// <summary>
/// The install step of <c>dydo statechart resume</c>, under a test-built lock whose one entry the fake server
/// serves over loopback. Expected values come from <c>dydo/reference/dydo-commands-utilities.md</c> (<c>resume</c>)
/// and DR 062 §4-§5: downloads are bounded and checked against the lock, archives are extracted safely,
/// all under the dependency lock; a failed install is non-success and places nothing. The release's own
/// lock names HTTPS hosts the sandbox cannot reach, so these rows drive <see cref="StatechartManaged"/> in
/// process, the seam the flow installs through. Each row fails before readiness, which part 3's
/// protocol-speaking stand-ins prove (DYD-3326).
/// </summary>
[Collection("StatechartProcess")]
public sealed class StatechartInstallTests : IDisposable
{
    private const string Served = "/node-v26.13.0-linux-x64.tar.gz";
    private readonly StatechartSandbox _sandbox;
    private readonly StatechartProcessEnvironment _environment;

    public StatechartInstallTests(EndToEndFixture fixture)
    {
        _sandbox = new StatechartSandbox(fixture.DllPath);
        _environment = new StatechartProcessEnvironment(_sandbox);
    }

    public void Dispose()
    {
        _environment.Dispose();
        _sandbox.Dispose();
    }

    [Fact]
    [Trait("Job", "contract: DR 062 §4 a download that differs from its lock entry is refused, and nothing is placed")]
    public async Task AServedArchiveThatDiffersFromItsLock_IsRefused_AndNothingIsPlaced()
    {
        // Not even an archive, so nothing past the integrity check could accept it.
        var url = _sandbox.Server.Serve(Served, "not the locked archive"u8.ToArray());
        var managed = Managed(new StatechartDownload("node", url, Sha256(Archive(("node/bin/node", "locked"))), 1024 * 1024));

        var error = await Assert.ThrowsAsync<IOException>(() => Install(managed));

        Assert.Contains("integrity mismatch", error.Message);
        Assert.Equal(["GET " + Served], _sandbox.Server.Requests);
        AssertNothingPlaced();
    }

    [Fact]
    [Trait("Job", "contract: DR 062 §4 a download larger than its locked compressed bound is refused before it is written")]
    public async Task ADownloadOverItsCompressedBound_IsRefused_AndNothingIsPlaced()
    {
        var bytes = Archive(("node/bin/node", "locked"));
        var url = _sandbox.Server.Serve(Served, bytes);
        var managed = Managed(new StatechartDownload("node", url, Sha256(bytes), bytes.Length - 1));

        var error = await Assert.ThrowsAsync<IOException>(() => Install(managed));

        Assert.Contains("compressed bound", error.Message);
        AssertNothingPlaced();
    }

    // No declared length to refuse up front: only the bound counted while the body streams can stop it.
    [Fact]
    [Trait("Job", "contract: DR 062 §4 a download that declares no length is refused once its body passes the locked compressed bound, before it is verified")]
    public async Task AnUndeclaredDownloadOverItsBound_IsRefusedWhileStreaming_AndNothingIsPlaced()
    {
        var bytes = Archive(("node/bin/node", "locked"));
        var url = _sandbox.Server.ServeUndeclared(Served, bytes);
        var managed = Managed(new StatechartDownload("node", url, Sha256(bytes), bytes.Length - 1));

        var error = await Assert.ThrowsAsync<IOException>(() => Install(managed));

        Assert.Contains("byte bound", error.Message);
        AssertNothingPlaced();
    }

    [Fact]
    [Trait("Job", "contract: DR 062 §5 a download the server does not answer is non-success, and nothing is placed")]
    public async Task ADownloadTheServerDoesNotHave_IsAnError_AndNothingIsPlaced()
    {
        var managed = Managed(new StatechartDownload("node", _sandbox.Server.Address + Served, Sha256([1]), 1024));

        await Assert.ThrowsAsync<HttpRequestException>(() => Install(managed));

        Assert.Equal(["GET " + Served], _sandbox.Server.Requests);
        AssertNothingPlaced();
    }

    [Theory]
    [InlineData("a path that climbs out", "path")]
    [InlineData("an absolute path", "path")]
    [InlineData("a link that leaves the archive", "link")]
    [Trait("Job", "contract: dydo-commands-utilities.md resume archives are extracted safely: an entry that would write outside its folder refuses the install and writes nothing outside")]
    public async Task ALockedArchiveThatWouldWriteOutside_IsRefused_AndWritesNothingOutside(string entry, string refusal)
    {
        // No runtime inside: an archive whose escape went unseen fails later, for another reason.
        var bytes = entry switch
        {
            "a path that climbs out" => Archive(("node/x", "/"), ("../../../../../../outside/escape", "escaped")),
            "an absolute path" => Archive(("node/x", "/"), (Path.Combine(_sandbox.Root, "outside") + "/escape", "escaped")),
            // The link row holds a decoy named like the outside target, so only the escape itself can refuse it.
            _ => Archive(("node/x", "/"), ("outside", "decoy"), ("node/out", "@../../../../../outside")),
        };

        await AssertRefusedWithNothingOutside(bytes, refusal);
    }

    // The filesystem follows a link before it applies "..", so a lexically contained target can leave; decoys as above.
    [Fact]
    [Trait("Job", "trap: a link through another link leaves the archive root although its lexical target stays inside")]
    public async Task ALinkThroughAnotherLinkThatLeavesTheArchive_IsRefused_AndWritesNothingOutside() =>
        await AssertRefusedWithNothingOutside(Archive(("a", "/"), ("a/b", "/"), ("d", "/"), ("a/outside", "decoy"), ("outside", "decoy"),
            ("a/b/l", "@../../d"), ("escape", "@a/b/l/../../outside")), "leaves its root");

    private async Task AssertRefusedWithNothingOutside(byte[] bytes, string refusal)
    {
        var managed = Managed(new StatechartDownload("node", _sandbox.Server.Serve(Served, bytes), Sha256(bytes), 1024 * 1024));

        var error = await Assert.ThrowsAsync<IOException>(() => Install(managed));

        Assert.Contains(refusal, error.Message);
        Assert.False(Directory.Exists(Path.Combine(_sandbox.Root, "outside")));
        Assert.Empty(Directory.GetFiles(_sandbox.Root, "escape", SearchOption.AllDirectories));
        AssertNothingPlaced();
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-utilities.md resume installs under the dependency lock: no download while another run holds it, cancelling the wait leaves nothing, and a released lock lets the install proceed")]
    public async Task AnInstall_WaitsForTheDependencyLock()
    {
        var bytes = Archive(("node/bin/node", "locked"));
        var managed = Managed(new StatechartDownload("node", _sandbox.Server.Serve(Served, bytes), Sha256([1]), 1024 * 1024));
        var parent = Path.GetDirectoryName(Store(_sandbox))!;
        Directory.CreateDirectory(parent);
        var holder = new FileStream(_sandbox.Inside(parent, Rid + ".install.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

        using (var cancel = new CancellationTokenSource())
        {
            var waiting = managed.InstallAsync(new(null, null, null, null), "", cancel.Token);
            // The observation window: an install that ignored the lock would ask the server well within it.
            await Task.WhenAny(waiting, Task.Delay(TimeSpan.FromSeconds(2)));
            Assert.False(waiting.IsCompleted);
            Assert.Empty(_sandbox.Server.Requests);
            await cancel.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        }
        AssertNothingPlaced();

        await holder.DisposeAsync();
        await Assert.ThrowsAsync<IOException>(() => Install(managed));
        Assert.Equal(["GET " + Served], _sandbox.Server.Requests);
    }

    private StatechartManaged Managed(StatechartDownload download) =>
        new(Home(_sandbox), Assets, Rid, [download]);

    private static Task<StatechartDependencies> Install(StatechartManaged managed) =>
        managed.InstallAsync(new(null, null, null, null), "", CancellationToken.None);

    // No component under the lock's folder and no install stage left beside it.
    private void AssertNothingPlaced()
    {
        var store = Store(_sandbox);
        Assert.False(Directory.Exists(Path.Combine(store, "node")));
        var parent = Path.GetDirectoryName(store)!;
        if (Directory.Exists(parent)) Assert.Empty(Directory.GetDirectories(parent, ".install-*"));
    }

    // A gzip tar of regular files; a body of / makes a directory, and one starting with @ a symbolic link to the rest.
    private static byte[] Archive(params (string Name, string Body)[] entries)
    {
        using var buffer = new MemoryStream();
        using (var gzip = new GZipStream(buffer, CompressionLevel.Fastest, leaveOpen: true))
        using (var tar = new TarWriter(gzip, TarEntryFormat.Pax))
        {
            foreach (var (name, body) in entries)
            {
                if (body == "/")
                {
                    tar.WriteEntry(new PaxTarEntry(TarEntryType.Directory, name));
                    continue;
                }
                if (body.StartsWith('@'))
                {
                    tar.WriteEntry(new PaxTarEntry(TarEntryType.SymbolicLink, name) { LinkName = body[1..] });
                    continue;
                }
                var entry = new PaxTarEntry(TarEntryType.RegularFile, name)
                {
                    DataStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(body)),
                    Mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
                };
                tar.WriteEntry(entry);
            }
        }
        return buffer.ToArray();
    }

    private static string Sha256(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
}
