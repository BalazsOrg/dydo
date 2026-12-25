namespace DynaDocs.Services;

using DynaDocs.Models;
using DynaDocs.Utils;

internal sealed partial class SafeDeleteService
{
    private static readonly string[] CapturedSettings = ["core.filemode", "core.ignorecase", "core.symlinks", "core.autocrlf", "core.eol"];

    private void Verify(SafeDeleteRepository repository, string entry, SafeDeleteManifest manifest)
    {
        var scratch = Path.Combine(repository.Root, ".proof-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        try
        {
            SafeDeleteGit.Require(scratch, "-c", "init.templateDir=", "init", "-b", "dydo-proof", "--object-format=" + manifest.ObjectFormat);
            SafeDeleteHistory.Import(scratch, entry, manifest);
            foreach (var tip in manifest.Tips) SafeDeleteGit.Require(scratch, "update-ref", tip.RecoveryRef(manifest.Id), tip.Oid, new string('0', tip.Oid.Length));
            SafeDeleteGit.Require(scratch, "update-ref", "HEAD", manifest.PrimaryOid);
            SafeDeleteGit.Require(scratch, "fsck", "--full", "--strict", "--no-reflogs");
            SafeDeleteHistory.CheckDependencies(scratch, manifest);
            if (manifest.Worktree != null)
            {
                Reconstruct(entry, scratch, manifest, independent: true);
                CheckReconstruction(scratch, manifest);
            }
            output.WriteLine("Independent proof passed: fresh object store; no alternates or inherited GIT_* variables; captured history, files, index and status verified");
        }
        finally { LinkSafeDelete.DeleteTree(scratch); }
    }

    private static void Reconstruct(string entry, string path, SafeDeleteManifest manifest, bool independent = false)
    {
        if (independent) SafeDeleteFiles.CopyGitInputs(path, entry, manifest, independent: true);
        else SafeDeleteFiles.CheckGitInputs(path, manifest);
        RestoreGitConfig(path, manifest, independent);
        SafeDeleteFiles.Copy(Path.Combine(entry, "files"), path, manifest.Files, true);
        var index = SafeDeleteGit.Require(path, "rev-parse", "--path-format=absolute", "--git-path", "index");
        SafeDeletePaths.NoLinks(index);
        File.Copy(Path.Combine(entry, "index"), index, true);
        SafeDeleteFiles.RestoreRoot(path, manifest);
    }

    // The copied index's stage and resolve-undo listings must equal the manifest's, whose every
    // object Import and CheckDependencies already proved present in the fresh proof object store.
    private static void CheckReconstruction(string path, SafeDeleteManifest manifest)
    {
        if (!SafeDeleteFiles.RootMatches(path, manifest) || !SafeDeleteFiles.Capture(path).SequenceEqual(manifest.Files) || SafeDeleteGit.Status(path) != manifest.Status
            || SafeDeleteHistory.IndexListing(path, "--stage") != manifest.IndexEntries
            || SafeDeleteHistory.IndexListing(path, "--resolve-undo") != manifest.ResolveUndoEntries)
            throw new InvalidDataException("Reconstructed file/index/status snapshot differs");
    }

    /// <summary>
    /// The shared settings that differ from the ones the worktree was archived with, or "" when none do. With
    /// worktree configuration on, a restored worktree gets its own copies, so shared ones do not matter.
    /// </summary>
    private static string ChangedSettings(string cwd, SafeDeleteManifest manifest, bool storedOnly)
    {
        if (manifest.Worktree == null || HasOwnConfig(cwd)) return "";
        string? Now(string key) => SafeDeleteGit.Read(cwd, "config", "--get", key) is { Ok: true } value ? value.Text.Trim() : null;
        return string.Join(", ", CapturedSettings.Select(key => (Key: key, Then: manifest.GitConfig.GetValueOrDefault(key), Now: Now(key)))
            .Where(setting => setting.Then != setting.Now && !(storedOnly && setting.Then == null))
            .Select(setting => $"{setting.Key} was {setting.Then ?? "unset"} and is now {setting.Now ?? "unset"}"));
    }

    private static bool HasOwnConfig(string cwd) =>
        SafeDeleteGit.Read(cwd, "config", "--bool", "--get", "extensions.worktreeConfig").Text.Trim() == "true";

    private static void CheckSettings(string cwd, SafeDeleteManifest manifest)
    {
        var changed = ChangedSettings(cwd, manifest, storedOnly: true);
        if (changed.Length > 0)
            throw new InvalidDataException($"Saved Git settings require extensions.worktreeConfig; shared configuration retained: {changed}. Set it back, or enable extensions.worktreeConfig, then restore again");
    }

    private static void RestoreGitConfig(string path, SafeDeleteManifest manifest, bool independent)
    {
        if (!independent && !HasOwnConfig(path))
        {
            CheckSettings(path, manifest);
            return;
        }
        var config = SafeDeleteGit.Require(path, "rev-parse", "--path-format=absolute", "--git-path", independent ? "config" : "config.worktree");
        SafeDeletePaths.NoLinks(config);
        foreach (var (key, value) in manifest.GitConfig)
            SafeDeleteGit.Require(path, "config", independent ? "--local" : "--worktree", "--replace-all", key, value);
    }

    private static (long Archive, long Scratch) Estimate(string cwd, SafeDeleteManifest manifest, bool source = true)
    {
        long objects = 0;
        if (source)
        {
            var sizes = SafeDeleteGit.Require(cwd, "cat-file", "--batch-all-objects", "--batch-check=%(objectsize)");
            foreach (var size in sizes.Split('\n', StringSplitOptions.RemoveEmptyEntries)) objects = checked(objects + long.Parse(size) + 128);
            foreach (var name in new[] { "index", "HEAD", "logs/HEAD", "logs/refs/heads/" + manifest.Branch, "info/exclude", "info/attributes" })
            {
                var path = SafeDeleteGit.Require(cwd, "rev-parse", "--path-format=absolute", "--git-path", name);
                SafeDeletePaths.NoLinks(path);
                if (File.Exists(path)) objects = checked(objects + new FileInfo(path).Length * 4);
            }
        }
        else objects = Directory.EnumerateFiles(cwd, "*", SearchOption.AllDirectories).Sum(file => new FileInfo(file).Length);
        var files = manifest.Files.Sum(file => checked(file.Length + 4096));
        var amount = checked(objects * 4 + files + 1048576);
        return (amount, amount);
    }

    private void CheckSpace(string volumePath, (long Archive, long Scratch) estimates, ArchiveConfig config)
    {
        var (available, total) = dependencies.Space(volumePath);
        var reserve = Math.Max(config.ReserveBytes, Math.Ceiling(config.ReservePercent * total / 100));
        output.WriteLine($"Space {volumePath}: archiveBytes={estimates.Archive}; proofScratchBytes={estimates.Scratch}; availableBytes={available}; totalBytes={total}; reserveBytes={config.ReserveBytes}; reservePercent={config.ReservePercent}; requiredReserveBytes={reserve}");
        if (available - (double)estimates.Archive - estimates.Scratch < reserve) throw new InvalidDataException("Free-space reserve would be violated; target retained");
    }
}
