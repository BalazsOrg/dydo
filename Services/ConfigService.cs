namespace DynaDocs.Services;

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DynaDocs.Models;
using DynaDocs.Serialization;
using DynaDocs.Utils;

public class ConfigService : IConfigService
{
    public const string ConfigFileName = ConfigFileLocator.FileName;
    public const string DefaultRoot = ConfigFileLocator.DefaultRoot;

    private readonly Dictionary<string, string?> _configFileCache = new();
    private readonly string? _repositoryStart;

    public ConfigService()
    {
    }

    private ConfigService(string repositoryStart) => _repositoryStart = repositoryStart;

    public static ConfigService WithinRepositoryOf(string start) => new(start);

    public string? FindConfigFile(string? startPath = null)
    {
        var cacheKey = _repositoryStart ?? startPath ?? Environment.CurrentDirectory;
        if (_configFileCache.TryGetValue(cacheKey, out var cached))
            return cached;

        var result = _repositoryStart == null
            ? ConfigFileLocator.WalkUpForFile(cacheKey, ConfigFileName)
            : WalkUpToRepositoryRoot(cacheKey);
        _configFileCache[cacheKey] = result;
        return result;
    }

    private static string? WalkUpToRepositoryRoot(string start)
    {
        for (var folder = new DirectoryInfo(start); folder != null; folder = folder.Parent)
        {
            var config = Path.Combine(folder.FullName, ConfigFileName);
            if (File.Exists(config))
                return config;
            if (IsIndependentRepository(folder.FullName))
                break;
        }
        return null;
    }

    internal static bool IsIndependentRepository(string folder)
    {
        if (!Path.Exists(Path.Combine(folder, ".git")))
            return false;
        var superproject = GitRunner.Run(folder, "rev-parse", "--show-superproject-working-tree");
        if (!superproject.Ok || superproject.Text.Trim().Length > 0)
            return false;
        var parent = new DirectoryInfo(folder).Parent?.FullName;
        return parent == null || (!SameRepository(folder, parent) && !HoldsDocsOfAProjectAbove(folder, parent));
    }

    internal static bool SameRepository(string folder, string other)
    {
        var (mine, theirs) = (CommonGitDirectory(folder), CommonGitDirectory(other));
        return mine != null && theirs != null && PathContainment.Same(mine, theirs);
    }

    private static string? CommonGitDirectory(string folder)
    {
        var common = GitRunner.Run(folder, "rev-parse", "--path-format=absolute", "--git-common-dir");
        return common.Ok ? common.Text.Trim() : null;
    }

    private static bool HoldsDocsOfAProjectAbove(string folder, string parent)
    {
        var config = ConfigFileLocator.WalkUpForFile(parent, ConfigFileName);
        if (config == null)
            return false;
        try
        {
            var project = Path.GetDirectoryName(config)!;
            var root = DocsFolder.FindInProject(project, ReadFile(config).Structure) ?? DocsFolder.RootOf(project);
            return PathContainment.Within(root, folder);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            return File.Exists(Path.Combine(folder, "index.md"));
        }
    }

    /// <summary>
    /// The nearest dydo.json, or null when there is none. A dydo.json that exists but cannot be
    /// read or parsed throws: callers such as the guard would otherwise run on defaults, the
    /// default root's off-limits file among them.
    /// </summary>
    public DydoConfig? LoadConfig(string? startPath = null) => Load(startPath, validateTesting: false);

    /// <summary><see cref="LoadConfig"/>, and the testing section validated as well.</summary>
    public DydoConfig? LoadConfigStrict(string? startPath = null) => Load(startPath, validateTesting: true);

    private DydoConfig? Load(string? startPath, bool validateTesting)
    {
        var configPath = FindConfigFile(startPath);
        return configPath == null ? null : ReadFile(configPath, validateTesting);
    }

    /// <summary>
    /// The dydo.json at <paramref name="path"/> as a config, by <see cref="Parse"/>. Bytes its
    /// encoding cannot hold throw, where a lenient read would decode them to other characters,
    /// and so does a root that runs through a file, which every lookup under it would take for
    /// a missing folder.
    /// </summary>
    internal static DydoConfig ReadFile(string path, bool validateTesting = false)
    {
        var config = Parse(Decode(File.ReadAllBytes(path)), validateTesting);
        var root = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, ConfigFileLocator.RootFolder(config.Structure.Root));
        if (ConfigFileLocator.FileInTheWay(root) is { } file)
            throw new InvalidDataException($"dydo.json structure.root runs through a file, not a folder: {file}");
        return config;
    }

    // JSON is UTF-8; a byte-order mark may name UTF-16 or UTF-32 instead. The mark is read here
    // rather than by a reader, which would swap in its own lenient decoder on finding one.
    internal static string Decode(byte[] bytes)
    {
        (Encoding encoding, int mark) = bytes switch
        {
            [0xEF, 0xBB, 0xBF, ..] => ((Encoding)new UTF8Encoding(false, true), 3),
            [0xFF, 0xFE, 0x00, 0x00, ..] => (new UTF32Encoding(false, false, true), 4),
            [0x00, 0x00, 0xFE, 0xFF, ..] => (new UTF32Encoding(true, false, true), 4),
            [0xFF, 0xFE, ..] => (new UnicodeEncoding(false, false, true), 2),
            [0xFE, 0xFF, ..] => (new UnicodeEncoding(true, false, true), 2),
            _ => (new UTF8Encoding(false, true), 0),
        };
        try
        {
            return encoding.GetString(bytes, mark, bytes.Length - mark);
        }
        catch (DecoderFallbackException ex)
        {
            throw new InvalidDataException($"dydo.json is not valid {encoding.WebName}: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// dydo.json's text as a config. Text that does not parse, a member of the wrong type, or an
    /// explicit null where the model has a value throws <see cref="InvalidDataException"/>.
    /// </summary>
    internal static DydoConfig Parse(string json, bool validateTesting = false)
    {
        try
        {
            if (validateTesting)
            {
                using var document = JsonDocument.Parse(json);
                ValidateTesting(document.RootElement);
            }
            var config = JsonSerializer.Deserialize(json, DydoConfigJsonContext.Default.DydoConfig)
                ?? throw new InvalidDataException("dydo.json could not be deserialized.");
            // Nullable annotations bind members, not list entries.
            if (config.Nudges.Contains(null!) || config.ScanExclude.Contains(null!))
                throw new InvalidDataException("dydo.json has a null entry in nudges or scanExclude.");
            if (!CanNameAFolder(config.Structure.Root))
                throw new InvalidDataException(
                    "dydo.json structure.root cannot name a folder: it holds a character no path can, or a part of it is longer than a file name can be (255 bytes; 255 UTF-16 units on Windows).");
            return config;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"dydo.json has Invalid JSON: {ex.Message}", ex);
        }
    }

    // A root that cannot name a folder names one that never exists, so its off-limits file would
    // read as missing. Judged on the text, not by a lookup: a lookup stops at the first missing
    // folder and never reaches a bad part after it. 255 is the name limit of ext4, APFS and NTFS
    // (bytes on the first two, UTF-16 units on NTFS). A drive ("C:", "C:\") or device ("\\?\")
    // prefix is not a name and is skipped; a UNC server and share, plain or extended
    // ("\\?\UNC\"), are names and are judged. An empty root has no parts and is valid.
    private static bool CanNameAFolder(string root)
    {
        if (root.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            return false;
        var parts = NamedParts(root).Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
        return parts.All(part => part.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
            && (OperatingSystem.IsWindows() ? part.Length : Encoding.UTF8.GetByteCount(part)) <= 255);
    }

    // The root with any prefix that is not a name taken off.
    private static string NamedParts(string root)
    {
        const string extendedUnc = @"\\?\UNC\";
        if (OperatingSystem.IsWindows() && root.StartsWith(extendedUnc, StringComparison.OrdinalIgnoreCase))
            return root[extendedUnc.Length..];
        var prefix = Path.GetPathRoot(root) ?? "";
        var unc = prefix.StartsWith(@"\\") && !prefix.StartsWith(@"\\?\") && !prefix.StartsWith(@"\\.\");
        return unc ? root : root[prefix.Length..];
    }

    /// <summary>
    /// Save configuration to dydo.json as an edit of the existing text: only members the config
    /// changed are rewritten, and nothing is written when none did. The bytes go to a flushed
    /// sibling that is then renamed over the target, so a failure at any step leaves the original
    /// file untouched.
    /// </summary>
    public void SaveConfig(DydoConfig config, string path)
        => SaveConfig(config, path, ConfigSaveOperations.Default);

    // Beside the target on purpose: File.Move is an atomic rename only within one filesystem.
    internal static string TemporarySiblingPath(string target) => $"{target}.{Guid.NewGuid():N}.tmp";

    // CreateNew refuses an existing name, so a colliding sibling is never opened or overwritten.
    internal static FileStream CreateNewSibling(string path) =>
        new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);

    internal void SaveConfig(DydoConfig config, string path, ConfigSaveOperations operations)
    {
        var original = StoredText.Read(path);
        var json = JsonText.Render(original?.Text, Patch(original?.Text, config));
        if (json == original?.Text)
            return;
        var bytes = JsonText.Encode(original, json);
        var temporaryPath = operations.ChooseTemporaryPath(path);
        FileStream? stream = null;
        // Only a sibling this invocation created is ours to delete: a collision owns nothing,
        // and a successful rename has already consumed it.
        var ownsTemporary = false;
        try
        {
            stream = operations.CreateNew(temporaryPath);
            ownsTemporary = true;
            operations.WriteAll(stream, bytes);
            operations.DurableFlush(stream);
            operations.Close(stream);
            stream = null;
            operations.Replace(temporaryPath, path);
            ownsTemporary = false;
        }
        finally
        {
            if (stream != null)
            {
                try { stream.Dispose(); }
                catch { }
            }

            if (ownsTemporary)
            {
                try { File.Delete(temporaryPath); }
                catch { }
            }
        }
    }

    // dydo.json is the user's file: only what changed between the model of the original and the
    // config being saved touches it, so unknown keys and members the model would default stay out.
    private static JsonNode Patch(string? original, DydoConfig config)
    {
        var updated = JsonSerializer.SerializeToNode(config, DydoConfigJsonContext.Default.DydoConfig)!;
        if (original == null)
            return updated;
        try
        {
            var current = JsonText.Parse(original);
            var model = JsonSerializer.Deserialize(original.TrimStart('﻿'), DydoConfigJsonContext.Default.DydoConfig);
            if (current is not JsonObject || model == null)
                return updated;
            var baseline = JsonSerializer.SerializeToNode(model, DydoConfigJsonContext.Default.DydoConfig);
            return JsonText.Merge(current, baseline, updated)!;
        }
        catch (JsonException)
        {
            return updated;
        }
    }

    private static void ValidateTesting(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("dydo.json root must be an object.");
        if (!root.TryGetProperty("testing", out var testing))
            return;
        if (testing.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("dydo.json testing.runner requires testing to be an object.");
        if (!testing.TryGetProperty("runner", out var runner))
            throw new InvalidDataException("dydo.json testing.runner is required.");
        if (runner.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("dydo.json testing.runner must be a nonempty array of strings.");

        var values = runner.EnumerateArray().ToList();
        if (values.Count == 0
            || values.Any(value => value.ValueKind != JsonValueKind.String
                || value.GetString()!.Contains('\0')))
            throw new InvalidDataException("dydo.json testing.runner must be a nonempty array of strings.");
        if (string.IsNullOrWhiteSpace(values[0].GetString()))
            throw new InvalidDataException("dydo.json testing.runner executable must not be blank.");
    }

    public string? GetProjectRoot(string? startPath = null)
    {
        var configPath = FindConfigFile(startPath);
        if (configPath == null)
            return null;

        return Path.GetDirectoryName(configPath);
    }

    public string GetDydoRoot(string? startPath = null)
    {
        var baseDir = GetProjectRoot(startPath) ?? startPath ?? Environment.CurrentDirectory;
        var rootFolder = ConfigFileLocator.RootFolder(LoadConfig(startPath)?.Structure.Root ?? DefaultRoot);
        return Path.Combine(baseDir, rootFolder);
    }

    /// <summary>
    /// Get the docs folder path (dydo root itself contains docs)
    /// </summary>
    public string GetDocsPath(string? startPath = null)
    {
        return GetDydoRoot(startPath);
    }

    public string GetChangelogPath(string? startPath = null)
    {
        return Path.Combine(GetDydoRoot(startPath), "project", "changelog");
    }
}
