namespace DynaDocs.Services;

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using DynaDocs.Models;
using DynaDocs.Serialization;

/// <summary>
/// The archive's subfolder for uncommitted work, <c>safe-delete-archive/.uncommitted/</c>, which
/// <c>dydo archive clean</c> fills: one <c>&lt;UTC timestamp&gt;-&lt;branch&gt;</c> folder per worktree with
/// <c>tracked.patch</c>, <c>staged.patch</c>, <c>untracked/</c>, <c>evidence/</c> and <c>manifest.json</c>. A ref
/// <c>refs/dydo-archive/&lt;id&gt;</c> keeps the entry's HEAD from git's garbage collection.
/// The entries the former <c>dydo clean</c> left in <c>dydo/clean-archive/</c> are listed, restored and pruned
/// where they are; nothing new is written there and nothing is moved.
/// When a folder on the way is a link, the archive is not used at all, so retention never reaches outside the git directory.
/// </summary>
internal sealed partial class UncommittedArchive(string gitCommonDirectory, long capBytes, Action<string> checkpoint)
{
    public static readonly TimeSpan Retention = TimeSpan.FromDays(90);

    public const string FolderName = ".uncommitted";

    /// <summary>The kind, and folder, of a tracked file's own bytes, kept when a Git filter changes them on the way in.</summary>
    public const string Working = "working";

    private const string StampFormat = "yyyyMMdd'T'HHmmss'Z'";
    private readonly string _root = Path.Combine(gitCommonDirectory, "dydo", "safe-delete-archive", FolderName);
    private readonly string _former = Path.Combine(gitCommonDirectory, "dydo", "clean-archive");

    public bool Exists => Directory.Exists(_root) || Directory.Exists(_former);

    /// <summary>A fresh entry path for <paramref name="label"/>; nothing is created.</summary>
    public string NewEntryPath(string label, DateTime utcNow)
    {
        // The name is also a ref name, where git refuses "..", a trailing "." and a trailing ".lock".
        var safe = UnsafeNameCharacters().Replace(label, "-").Replace("..", "-", StringComparison.Ordinal).Replace(".lock", "-lock", StringComparison.Ordinal).TrimEnd('.');
        var name = utcNow.ToString(StampFormat, CultureInfo.InvariantCulture) + "-" + safe;
        var path = Path.Combine(_root, name);
        for (var suffix = 2; Directory.Exists(path) || Directory.Exists(Path.Combine(_former, Path.GetFileName(path))) || Anchored(Path.GetFileName(path)); suffix++)
            path = Path.Combine(_root, $"{name}-{suffix}");
        return path;
    }

    /// <summary>
    /// Copies the work beside its final place, proves the copy from the bytes on disk, and only then gives it
    /// the entry's name. A failed write leaves no entry and removes what it wrote.
    /// </summary>
    public void Write(string entry, ArchivePlan plan, UncommittedSnapshot snapshot, WorktreeEntry tree, DateTime utcNow)
    {
        ThrowIfLinked();
        var name = Path.GetFileName(entry);
        var staging = Path.Combine(_root, ".incomplete-" + name + "-" + Guid.NewGuid().ToString("N")[..8]);
        var anchored = false;
        try
        {
            Directory.CreateDirectory(staging);
            if (snapshot.WorkingTree != snapshot.HeadTree)
                SafeDeletePaths.Write(TrackedPatch(staging), snapshot.Patch(snapshot.WorkingTree));
            if (snapshot.StagedTree != snapshot.HeadTree)
                SafeDeletePaths.Write(StagedPatch(staging), snapshot.Patch(snapshot.StagedTree));
            var manifest = new UncommittedManifest
            {
                Worktree = tree.Path,
                Branch = tree.Branch,
                Head = tree.Head,
                ArchivedUtc = utcNow,
                WorkingTree = snapshot.WorkingTree,
                StagedTree = snapshot.StagedTree,
                Files =
                [
                    .. plan.Tracked.Select(path => new UncommittedFile(path, "tracked", SizeOf(Path.Combine(tree.Path, path)))),
                    .. Filtered(tree.Path, plan.Tracked).Select(path => Copy(tree.Path, path, Working, staging)),
                    .. plan.Untracked.Select(path => Copy(tree.Path, path, "untracked", staging)),
                    .. plan.Evidence.Select(path => Copy(tree.Path, path, "evidence", staging)),
                ],
                Links = [.. plan.Links.Select(link => new UncommittedLink(link.Path, link.LinksTo, link.Target))],
            };
            SafeDeletePaths.Write(Path.Combine(staging, "manifest.json"),
                JsonSerializer.SerializeToUtf8Bytes(manifest, SafeDeleteJsonContext.Default.UncommittedManifest));
            checkpoint("before-proof");
            Prove(staging, tree.Path, Read(staging)).Dispose();
            SafeDeleteGit.Require(gitCommonDirectory, "update-ref", Anchor(name), tree.Head!, new string('0', tree.Head!.Length));
            anchored = true;
            Directory.Move(staging, entry);
        }
        catch
        {
            if (anchored)
                SafeDeleteGit.Read(gitCommonDirectory, "update-ref", "--no-deref", "-d", Anchor(name), tree.Head!);
            Discard(staging);
            throw;
        }
    }

    /// <summary>The one entry <paramref name="id"/> names, in either folder, or null.</summary>
    public string? Find(string id)
    {
        if (!EntryName().IsMatch(id))
            return null;
        ThrowIfLinked();
        var found = new[] { _root, _former }.Select(root => SafeDeletePaths.Child(root, id)).Where(Directory.Exists).ToList();
        return found.Count > 1
            ? throw new InvalidDataException($"Two archive entries are named {id}: {string.Join(" and ", found)}; rename one folder, then restore it")
            : found.SingleOrDefault();
    }

    /// <summary>
    /// The entry's manifest and the trees its patches make, after checking every copied file against the manifest.
    /// Throws, naming the damage, when the entry cannot rebuild what it says it holds.
    /// </summary>
    public static UncommittedSnapshot Prove(string entry, string directory, UncommittedManifest manifest)
    {
        SafeDeleteStore.CheckContainer(entry);
        foreach (var file in manifest.Files!.Where(file => file.Kind != "tracked"))
        {
            var copy = new FileInfo(LinkSafeDelete.Extended(SafeDeletePaths.Child(Path.Combine(entry, file.Kind), file.Path)));
            if (!copy.Exists || copy.Length != file.Bytes || file.Sha256 != null && SafeDeletePaths.Hash(copy.FullName) != file.Sha256)
                throw new InvalidDataException($"Archived file is missing or damaged: {file.Kind}/{file.Path}");
        }

        if (manifest.Files!.Any(file => file.Kind == "tracked") && !File.Exists(TrackedPatch(entry)) && !File.Exists(StagedPatch(entry)))
            throw new InvalidDataException("Archived patch is missing");
        var trees = UncommittedSnapshot.Of(directory, manifest.Head!, TrackedPatch(entry), StagedPatch(entry));
        if ((manifest.WorkingTree ?? trees.WorkingTree) == trees.WorkingTree && (manifest.StagedTree ?? trees.StagedTree) == trees.StagedTree)
            return trees;
        trees.Dispose();
        throw new InvalidDataException("Archived patch does not rebuild the work the entry names");
    }

    public static UncommittedManifest Read(string entry)
    {
        var manifest = JsonSerializer.Deserialize(File.ReadAllBytes(Path.Combine(entry, "manifest.json")), SafeDeleteJsonContext.Default.UncommittedManifest);
        // Links came later than the first entries; every other field was always written.
        if (manifest is not { Worktree.Length: > 0, Head.Length: 40 or 64, Files: not null } || !manifest.Head.All(char.IsAsciiHexDigit)
            || manifest.Files.Any(file => file is not { Path.Length: > 0, Kind: "tracked" or Working or "untracked" or "evidence" })
            || manifest.Links?.Any(link => link is not { Path.Length: > 0, Target.Length: > 0 }) == true)
            throw new InvalidDataException("Invalid manifest.json");
        return manifest;
    }

    public static string TrackedPatch(string entry) => Path.Combine(entry, "tracked.patch");

    public static string StagedPatch(string entry) => Path.Combine(entry, "staged.patch");

    /// <summary>
    /// Entries older than <see cref="Retention"/> go, then the oldest until both folders fit the cap.
    /// <paramref name="keep"/> (this run's entries) is never pruned. Returns each pruned entry with why;
    /// throws, pruning nothing, when the archive sits behind a link.
    /// </summary>
    public List<string> Prune(DateTime utcNow, IReadOnlySet<string> keep, bool dryRun)
    {
        if (!dryRun)
            KeepFormerCommits();
        var pruned = new List<string>();
        var remaining = new List<(string Path, long Bytes)>();
        foreach (var (path, stamp) in Entries())
        {
            if (!keep.Contains(path) && utcNow - stamp > Retention)
                pruned.Add(Remove(path, "older than 90 days", dryRun));
            else
                remaining.Add((path, SizeOf(path)));
        }

        var total = remaining.Sum(entry => entry.Bytes);
        foreach (var (path, bytes) in remaining.Where(entry => !keep.Contains(entry.Path)))
        {
            if (total <= capBytes)
                break;
            pruned.Add(Remove(path, $"archive over its {capBytes / (1024 * 1024)} MB cap", dryRun));
            total -= bytes;
        }

        return pruned;
    }

    // The former dydo clean did not keep an entry's commit, so a garbage collection could take it before the entry expired.
    private void KeepFormerCommits()
    {
        foreach (var entry in Entries().Select(entry => entry.Path).Where(path => Path.GetDirectoryName(path) == _former))
        {
            var name = Path.GetFileName(entry);
            if (TryRead(entry) is { } manifest && !Anchored(name) && SafeDeleteGit.Read(gitCommonDirectory, "cat-file", "-e", manifest.Head + "^{commit}").Ok)
                SafeDeleteGit.Read(gitCommonDirectory, "update-ref", "--", Anchor(name), manifest.Head!, new string('0', manifest.Head!.Length));
        }
    }

    /// <summary>Prints every entry, newest first, with what it holds and when it expires; false when there is none.</summary>
    public bool List(TextWriter output)
    {
        var entries = Entries().Reverse().ToList();
        foreach (var (path, stamp) in entries)
            output.WriteLine($"{Path.GetFileName(path)}: {Describe(path)}; expires {stamp + Retention:O}, or sooner past clean.archiveSizeCapMb; {Megabytes(SizeOf(path))} in {path}");
        var stopped = Directory.Exists(_root) ? Directory.GetDirectories(_root, ".incomplete-*") : [];
        foreach (var path in stopped)
            output.WriteLine($"{Path.GetFileName(path)}: copy of a run that was stopped before it removed anything; retained in {path}");
        return entries.Count + stopped.Length > 0;
    }

    // Every folder from the git directory down to an entry is real, so what is enumerated is inside it.
    private void ThrowIfLinked()
    {
        foreach (var folder in new[] { Path.GetDirectoryName(_former)!, _former, Path.GetDirectoryName(_root)!, _root })
        {
            var info = new FileInfo(LinkSafeDelete.Extended(folder));
            // A missing path reports every attribute bit (-1), so existence is checked first.
            if ((int)info.Attributes != -1 && LinkSafeDelete.IsLink(info))
                throw new IOException($"{folder} is a link, and dydo archive does not follow it out of the git directory; "
                    + "replace it with a real folder");
        }
    }

    private IEnumerable<(string Path, DateTime Stamp)> Entries()
    {
        ThrowIfLinked();
        return new[] { _root, _former }.Where(Directory.Exists).SelectMany(Directory.EnumerateDirectories)
            .Select(path => (Path: path, Match: EntryName().Match(Path.GetFileName(path))))
            .Where(entry => entry.Match.Success)
            .Select(entry => (entry.Path, DateTime.ParseExact(entry.Match.Groups["stamp"].Value, StampFormat,
                CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal)))
            .OrderBy(entry => entry.Item2)
            .ThenBy(entry => entry.Path, StringComparer.Ordinal);
    }

    // The ref goes last: a run stopped in between leaves a spare ref, never an entry without its HEAD.
    private string Remove(string path, string reason, bool dryRun)
    {
        var name = Path.GetFileName(path);
        try
        {
            if (!dryRun)
            {
                LinkSafeDelete.DeleteTree(path);
                if (Anchored(name))
                    SafeDeleteGit.Read(gitCommonDirectory, "update-ref", "--no-deref", "-d", Anchor(name));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            reason += $"; deleting it failed: {ex.Message}";
        }

        return $"{name} ({reason})";
    }

    private static string Anchor(string name) => "refs/dydo-archive/" + name;

    private bool Anchored(string name) => SafeDeleteGit.Ref(gitCommonDirectory, Anchor(name)) != null;

    private static void Discard(string staging)
    {
        try
        {
            LinkSafeDelete.DeleteTree(staging);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // It keeps its .incomplete- name, so it never passes for an entry; the worktree still holds the work.
        }
    }

    private static string Describe(string entry)
    {
        if (TryRead(entry) is not { } manifest)
            return "uncommitted work (no readable manifest.json)";
        var files = manifest.Files!.Count(file => file.Kind != Working);
        var links = manifest.Links is { Count: > 0 } some ? $", {some.Count} link(s)" : "";
        return $"uncommitted work of {manifest.Worktree}, {files} file(s){links} on {manifest.Branch ?? "a detached HEAD"} at {manifest.Head}";
    }

    private static UncommittedManifest? TryRead(string entry)
    {
        try
        {
            return Read(entry);
        }
        catch (Exception ex) when (ArchiveFailure.Expected(ex))
        {
            return null;
        }
    }

    // A patch holds what a clean filter (LFS, a notebook stripper) makes of a file, so such a file is copied as it is too.
    private static IEnumerable<string> Filtered(string worktree, IReadOnlyList<string> tracked)
    {
        foreach (var paths in tracked.Where(path => new FileInfo(Path.Combine(worktree, path)) is { Exists: true, LinkTarget: null }).Chunk(200))
        {
            var listed = GitRunner.RunIsolated(worktree, SafeDeleteGit.Environment, ["check-attr", "-z", "filter", "--", .. paths]);
            if (!listed.Ok)
                throw new InvalidDataException($"git could not read its attributes: {listed.Error}");
            // Three fields per file: its path, the attribute's name and its value.
            foreach (var field in listed.Entries.Chunk(3).Where(field => field[2] is not ("unspecified" or "unset")))
                yield return field[0];
        }
    }

    private static UncommittedFile Copy(string worktree, string relativePath, string kind, string staging)
    {
        var source = LinkSafeDelete.Extended(Path.Combine(worktree, relativePath));
        var destination = LinkSafeDelete.Extended(Path.Combine(staging, kind, relativePath));
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Copy(source, destination);
        return new UncommittedFile(relativePath, kind, new FileInfo(destination).Length, SafeDeletePaths.Hash(source));
    }

    private static long SizeOf(string path)
    {
        var extended = LinkSafeDelete.Extended(path);
        if (File.Exists(extended))
            return new FileInfo(extended).Length;
        if (!Directory.Exists(extended))
            return 0;
        return new DirectoryInfo(extended).EnumerateFiles("*", SearchOption.AllDirectories).Sum(file => file.Length);
    }

    private static string Megabytes(long bytes) =>
        (bytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";

    [GeneratedRegex(@"^(?<stamp>\d{8}T\d{6}Z)-")]
    private static partial Regex EntryName();

    [GeneratedRegex(@"[^A-Za-z0-9._-]+")]
    private static partial Regex UnsafeNameCharacters();
}
