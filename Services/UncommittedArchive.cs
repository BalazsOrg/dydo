namespace DynaDocs.Services;

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using DynaDocs.Models;
using DynaDocs.Serialization;

/// <summary>
/// The archive's subfolder for uncommitted work, <c>safe-delete-archive/.uncommitted/</c>, which
/// <c>dydo archive clean</c> fills: one <c>&lt;UTC timestamp&gt;-&lt;branch&gt;</c> folder per worktree with
/// <c>tracked.patch</c>, <c>staged.patch</c>, <c>working/</c>, <c>untracked/</c>, <c>evidence/</c>, <c>ignored/</c> and
/// <c>manifest.json</c>. A ref <c>refs/dydo-archive/&lt;id&gt;</c> keeps the entry's commits from git's garbage collection.
/// The entries the former <c>dydo clean</c> left in <c>dydo/clean-archive/</c> are listed, restored and pruned
/// where they are; nothing new is written there and nothing is moved.
/// When a folder on the way is a link, the archive is not used at all, so retention never reaches outside the git directory.
/// </summary>
internal sealed partial class UncommittedArchive(string gitCommonDirectory, long capBytes, Action<string> checkpoint)
{
    public static readonly TimeSpan Retention = TimeSpan.FromDays(90);

    public const string FolderName = ".uncommitted";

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
    public void Write(string entry, WorktreeWork work, DateTime utcNow)
    {
        var (tree, snapshot, plan) = (work.Tree, work.Snapshot, work.Plan);
        ThrowIfLinked();
        var name = Path.GetFileName(entry);
        // git rm --cached leaves a file that is both a tracked deletion and an untracked or ignored file: one copy is enough.
        var elsewhere = plan.Untracked.Concat(plan.Evidence).Concat(plan.Ignored).ToHashSet(StringComparer.Ordinal);
        var staging = Path.Combine(_root, ".incomplete-" + name + "-" + Guid.NewGuid().ToString("N")[..8]);
        string? anchor = null;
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
                    .. plan.Tracked.Select(path => !elsewhere.Contains(path) && HasOwnBytes(tree.Path, path) ? Copy(tree.Path, path, "tracked", staging) : new UncommittedFile(path, "tracked", 0)),
                    .. plan.Untracked.Select(path => Copy(tree.Path, path, "untracked", staging)),
                    .. plan.Evidence.Select(path => Copy(tree.Path, path, "evidence", staging)),
                    .. plan.Ignored.Select(path => Copy(tree.Path, path, "ignored", staging)),
                ],
                Commits = [.. work.Commits],
                Links = [.. plan.Links.Select(link => new UncommittedLink(link.Path, link.LinksTo, link.Target))],
            };
            SafeDeletePaths.Write(Path.Combine(staging, "manifest.json"),
                JsonSerializer.SerializeToUtf8Bytes(manifest, SafeDeleteJsonContext.Default.UncommittedManifest));
            if (Full(FilesIn(staging).Where(file => file.Name != "manifest.json").Sum(file => file.Length), 0, utcNow) is { } full)
                throw new IOException(full);
            checkpoint("before-proof");
            var written = Read(staging);
            Prove(staging, work.Directory, written).Dispose();
            checkpoint("before-rehearsal");
            if (plan.Tracked.Count > 0)
                UncommittedRebuild.Rehearse(staging, written, work.Directory, plan.Tracked);
            var kept = Keeper(tree.Head!, work.Commits);
            SafeDeleteGit.Require(gitCommonDirectory, "update-ref", Anchor(name), kept, new string('0', kept.Length));
            anchor = kept;
            Directory.Move(staging, entry);
        }
        catch
        {
            if (anchor != null)
                SafeDeleteGit.Read(gitCommonDirectory, "update-ref", "--no-deref", "-d", Anchor(name), anchor);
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
        foreach (var file in manifest.Files!.Where(file => file.Kind != "tracked" || file.Sha256 != null))
        {
            var copy = new FileInfo(CopyOf(entry, file));
            if (!copy.Exists || copy.Length != file.Bytes || file.Sha256 != null && SafeDeletePaths.Hash(copy.FullName) != file.Sha256)
                throw new InvalidDataException($"Archived file is missing or damaged: {file.Kind}/{file.Path}");
        }

        // A newer entry names its trees, which only its patches make. It has no patch when Git sees no change in its files.
        if (manifest.WorkingTree == null && manifest.Files!.Any(file => file.Kind == "tracked") && !File.Exists(TrackedPatch(entry)) && !File.Exists(StagedPatch(entry)))
            throw new InvalidDataException("Archived patch is missing");
        var trees = UncommittedSnapshot.Of(directory, manifest.Head!, entry, manifest);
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
            || manifest.Files.Any(file => file is not { Path.Length: > 0, Kind: "tracked" or "untracked" or "evidence" or "ignored" })
            || manifest.Commits?.Any(commit => commit == null || commit.Length != manifest.Head.Length || !commit.All(char.IsAsciiHexDigit)) == true
            || manifest.Links?.Any(link => link is not { Path.Length: > 0, Target.Length: > 0 }) == true)
            throw new InvalidDataException("Invalid manifest.json");
        return manifest;
    }

    /// <summary>Where the entry keeps a file's bytes: a tracked file's in <c>working/</c>, any other's in its kind's folder.</summary>
    public static string CopyOf(string entry, UncommittedFile file) =>
        LinkSafeDelete.Extended(SafeDeletePaths.Child(Path.Combine(entry, FolderOf(file.Kind)), file.Path));

    private static string FolderOf(string kind) => kind == "tracked" ? "working" : kind;

    public static string TrackedPatch(string entry) => Path.Combine(entry, "tracked.patch");

    public static string StagedPatch(string entry) => Path.Combine(entry, "staged.patch");

    /// <summary>
    /// Removes the entries past their retention and returns each with why. Throws, pruning nothing, when the archive sits behind a link.
    /// </summary>
    public List<string> Prune(DateTime utcNow, bool dryRun)
    {
        if (!dryRun)
            KeepFormerCommits();
        return [.. Entries().Where(entry => utcNow - entry.Stamp > Retention).ToList().Select(entry => Remove(entry.Path, "older than 90 days", dryRun))];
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

    /// <summary>Prints every entry, newest first, with what it holds and when it expires; returns how many there are and how many cannot be read.</summary>
    public (int Entries, int Damaged) List(TextWriter output)
    {
        var entries = Entries().Reverse().ToList();
        foreach (var (path, stamp) in entries)
            output.WriteLine($"{Path.GetFileName(path)}: {WorktreeEntry.OneLine(Describe(path))}; expires {stamp + Retention:O}; {Megabytes(SizeOf(path))} in {path}");
        var stopped = Directory.Exists(_root) ? Directory.GetDirectories(_root, ".incomplete-*") : [];
        foreach (var path in stopped)
            output.WriteLine($"{Path.GetFileName(path)}: copy of a run that was stopped before it removed anything; retained in {path}");
        return (entries.Count + stopped.Length, entries.Count(entry => TryRead(entry.Path) == null));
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
        var links = manifest.Links is { Count: > 0 } some ? $", {some.Count} link(s)" : "";
        return $"uncommitted work of {manifest.Worktree}, {manifest.Files!.Count} file(s){links} on {manifest.Branch ?? "a detached HEAD"} at {manifest.Head}";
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

    // The patch holds what Git makes of a file (LFS, line endings, ident), so the file's own bytes are kept beside it.
    // A path behind a link has none: a folder replaced by a link leads out of the worktree.
    private static bool HasOwnBytes(string worktree, string path) =>
        File.Exists(LinkSafeDelete.Extended(Path.Combine(worktree, path))) && ArchivePlan.LinkOnPath(worktree, path) == null;

    // One commit that has all of them as parents, so one ref keeps them; HEAD itself when there is no other.
    private string Keeper(string head, IReadOnlyList<string> commits)
    {
        var others = commits.Where(commit => commit != head).ToList();
        if (others.Count == 0)
            return head;
        var identity = new Dictionary<string, string>
        {
            ["GIT_AUTHOR_NAME"] = "dydo", ["GIT_AUTHOR_EMAIL"] = "dydo@localhost", ["GIT_COMMITTER_NAME"] = "dydo", ["GIT_COMMITTER_EMAIL"] = "dydo@localhost",
        };
        var keeper = GitRunner.RunIsolated(gitCommonDirectory, identity,
            ["commit-tree", head + "^{tree}", "-m", "Commits kept by dydo archive", "-p", head, .. others.SelectMany(commit => new[] { "-p", commit })]);
        return keeper.Ok ? keeper.Text.Trim() : throw new InvalidDataException($"git could not keep its commits: {keeper.Error}");
    }

    private static UncommittedFile Copy(string worktree, string relativePath, string kind, string staging)
    {
        var source = LinkSafeDelete.Extended(Path.Combine(worktree, relativePath));
        var destination = LinkSafeDelete.Extended(Path.Combine(staging, FolderOf(kind), relativePath));
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Copy(source, destination);
        return new UncommittedFile(relativePath, kind, new FileInfo(destination).Length, SafeDeletePaths.Hash(source));
    }

    /// <summary>About how many bytes archiving <paramref name="plan"/> takes: its files, without the patches.</summary>
    public static long SizeOf(string worktree, ArchivePlan plan) => Sizes(worktree, plan).Sum(file => file.Bytes);

    private static List<(string Path, long Bytes)> Sizes(string worktree, ArchivePlan plan) =>
        [.. new[] { plan.Tracked, plan.Untracked, plan.Evidence, plan.Ignored }.SelectMany(paths => paths).Select(path => (path, SizeOf(Path.Combine(worktree, path))))];

    /// <summary>
    /// Why the archive has no room for <paramref name="plan"/>, with what is large and the ways on, or null.
    /// <paramref name="planned"/> is what a dry run would have added. An entry never goes to make room: it may be the only copy.
    /// </summary>
    public string? NoRoomFor(string worktree, ArchivePlan plan, long planned, DateTime utcNow)
    {
        var sizes = Sizes(worktree, plan);
        if (Full(sizes.Sum(file => file.Bytes), planned, utcNow) is not { } full)
            return null;
        var large = string.Join(", ", sizes.OrderByDescending(file => file.Bytes).Take(3).Select(file => $"{file.Path} {Megabytes(file.Bytes)}"));
        return $"{full}. Its largest files: {large}. Commit or move those, raise clean.archiveSizeCapMb in dydo.json"
            + (NestedRepositories.Any(worktree) ? "" : $", or run dydo archive worktree {worktree}, which has no such limit");
    }

    private string? Full(long added, long planned, DateTime utcNow)
    {
        if (added == 0)
            return null;
        var held = planned + Entries().Where(entry => utcNow - entry.Stamp <= Retention).Sum(entry => SizeOf(entry.Path));
        return held + added <= capBytes ? null
            : $"its uncommitted work takes {Megabytes(added)}, and the archive already holds {Megabytes(held)} of the {Megabytes(capBytes)} that clean.archiveSizeCapMb allows";
    }

    private static long SizeOf(string path)
    {
        var extended = LinkSafeDelete.Extended(path);
        if (File.Exists(extended))
            return new FileInfo(extended).Length;
        if (!Directory.Exists(extended))
            return 0;
        return FilesIn(extended).Sum(file => file.Length);
    }

    private static IEnumerable<FileInfo> FilesIn(string folder) => new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories);

    internal static string Megabytes(long bytes) =>
        (bytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";

    [GeneratedRegex(@"^(?<stamp>\d{8}T\d{6}Z)-")]
    private static partial Regex EntryName();

    [GeneratedRegex(@"[^A-Za-z0-9._-]+")]
    private static partial Regex UnsafeNameCharacters();
}
