namespace DynaDocs.Tests.Statechart;

using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using DynaDocs.Services.Statechart;

// Dependency-free stand-ins for the managed runtimes, the checker jar and the dependency lock. Each one still faces the
// product's own checks: archives are fetched, verified and extracted, and the jar's identity is whatever lock pins it.
internal static class StatechartStandIns
{
    // A jar the checker hashes but never runs.
    public static byte[] Jar()
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = zip.CreateEntry("META-INF/MANIFEST.MF");
            entry.LastWriteTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
            using var writer = new StreamWriter(entry.Open());
            writer.Write("Manifest-Version: 1.0\nCreated-By: dydo checker stand-in\n");
        }
        return buffer.ToArray();
    }

    public static string Sha256(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    // A gzip tar of the given files, in the layout the locked runtime archives use.
    public static byte[] TarGz(params (string Path, string Content)[] files)
    {
        using var buffer = new MemoryStream();
        using (var gzip = new GZipStream(buffer, CompressionLevel.Fastest, leaveOpen: true))
        using (var tar = new TarWriter(gzip, TarEntryFormat.Pax, leaveOpen: true))
        {
            foreach (var (path, content) in files)
            {
                var entry = new PaxTarEntry(TarEntryType.RegularFile, path)
                {
                    Mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                        UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute,
                    DataStream = new MemoryStream(Encoding.UTF8.GetBytes(content))
                };
                tar.WriteEntry(entry);
            }
        }
        return buffer.ToArray();
    }

    // The real embedded payload under a test-built lock: the manifest names the lock's digest, so every product check holds.
    public static StatechartAssets Assets(JsonObject dependencyLock)
    {
        var lockBytes = Encoding.UTF8.GetBytes(dependencyLock.ToJsonString());
        using var stream = typeof(StatechartAssets).Assembly.GetManifestResourceStream("Statechart/manifest.json")!;
        var manifest = JsonNode.Parse(stream)!.AsObject();
        manifest["dependencyLockSha256"] = Sha256(lockBytes);
        return new StatechartAssets(new Dictionary<string, byte[]>
        {
            ["Statechart/manifest.json"] = Encoding.UTF8.GetBytes(manifest.ToJsonString()),
            ["Statechart/lock.json"] = lockBytes
        });
    }

    // A lock for this platform naming the served archives; only the checker row matters when nothing is downloaded.
    public static JsonObject Lock(string root, IReadOnlyDictionary<string, byte[]> served, string checker) => new()
    {
        ["schema"] = 1, ["protocol"] = 1,
        ["platforms"] = new JsonArray(new JsonObject
        {
            ["rid"] = StatechartRuntime.Identifier,
            ["node"] = Row(root, "/node/node.tar.gz", served),
            ["java"] = Row(root, "/java/java.tar.gz", served)
        }),
        ["tlc"] = new JsonObject { ["version"] = "1.7.4", ["url"] = root + "/tlc/tla2tools.jar", ["sha256"] = checker },
        ["pele"] = new JsonObject { ["version"] = "1.9.0", ["url"] = root + "/pele/pele.tgz", ["entry"] = "dist/pele.js",
            ["integrity"] = served.TryGetValue("/pele/pele.tgz", out var pele) ? "sha512-" + Convert.ToBase64String(SHA512.HashData(pele)) : "sha512-none" }
    };

    private static JsonObject Row(string root, string path, IReadOnlyDictionary<string, byte[]> served) => new()
    {
        ["version"] = "stand-in", ["url"] = root + path,
        ["sha256"] = served.TryGetValue(path, out var bytes) ? Sha256(bytes) : new string('0', 64)
    };
}
