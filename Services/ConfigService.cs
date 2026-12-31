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

    public DydoConfig? LoadConfig(string? startPath = null) => Load(startPath, validateTesting: false);

    /// <summary><see cref="LoadConfig"/>, and the testing section validated as well.</summary>
    public DydoConfig? LoadConfigStrict(string? startPath = null) => Load(startPath, validateTesting: true);

    private DydoConfig? Load(string? startPath, bool validateTesting)
    {
        var configPath = FindConfigFile(startPath);
        return configPath == null ? null : ReadFile(configPath, validateTesting);
    }

    internal static DydoConfig ReadFile(string path, bool validateTesting = false) =>
        ReadFile(path, out _, validateTesting);

    internal static DydoConfig ReadFile(string path, out byte[] original, bool validateTesting = false)
    {
        original = File.ReadAllBytes(path);
        var config = Parse(Decode(original), validateTesting);
        var root = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, ConfigFileLocator.RootFolder(config.Structure.Root));
        if (ConfigFileLocator.FileInTheWay(root) is { } file)
            throw new InvalidDataException($"dydo.json structure.root runs through a file, not a folder: {file}");
        return config;
    }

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

    private static bool CanNameAFolder(string root)
    {
        if (root.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            return false;
        var parts = NamedParts(root).Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
        return parts.All(part => part.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
            && (OperatingSystem.IsWindows() ? part.Length : Encoding.UTF8.GetByteCount(part)) <= 255);
    }

    private static string NamedParts(string root)
    {
        const string extendedUnc = @"\\?\UNC\";
        if (OperatingSystem.IsWindows() && root.StartsWith(extendedUnc, StringComparison.OrdinalIgnoreCase))
            return root[extendedUnc.Length..];
        var prefix = Path.GetPathRoot(root) ?? "";
        var unc = prefix.StartsWith(@"\\") && !prefix.StartsWith(@"\\?\") && !prefix.StartsWith(@"\\.\");
        return unc ? root : root[prefix.Length..];
    }

    public void SaveConfig(DydoConfig config, string path)
        => SaveConfig(config, path, ConfigSaveOperations.Default);

    // QUIRK(.NET): File.Move is an atomic rename only within one file system.
    internal static string TemporarySiblingPath(string target) => $"{target}.{Guid.NewGuid():N}.tmp";

    internal static FileStream CreateNewSibling(string path) =>
        new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);

    internal void SaveConfig(DydoConfig config, string path, ConfigSaveOperations operations) =>
        SaveIfUnchanged(config, path, StoredText.ReadBytes(path), operations);

    internal static void SaveIfUnchanged(DydoConfig config, string path, byte[]? source,
        ConfigSaveOperations? operations = null)
    {
        operations ??= ConfigSaveOperations.Default;
        var original = StoredText.FromBytes(source);
        var json = JsonText.Render(original?.Text, Patch(original?.Text, config));
        if (json == original?.Text)
        {
            StoredText.RequireUnchanged(path, source);
            return;
        }
        var bytes = JsonText.Encode(original, json);
        var temporaryPath = operations.ChooseTemporaryPath(path);
        FileStream? stream = null;
        var ownsTemporary = false;
        try
        {
            stream = operations.CreateNew(temporaryPath);
            ownsTemporary = true;
            operations.WriteAll(stream, bytes);
            operations.DurableFlush(stream);
            operations.Close(stream);
            stream = null;
            StoredText.RequireUnchanged(path, source);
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
