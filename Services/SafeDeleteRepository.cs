namespace DynaDocs.Services;

using DynaDocs.Models;
using DynaDocs.Utils;

internal sealed class SafeDeleteRepository
{
    internal string Directory { get; }
    internal string Common { get; }
    internal string Root => Path.Combine(Common, "dydo", "safe-delete-archive");
    internal List<WorktreeEntry> Trees { get; }

    internal SafeDeleteRepository(string directory)
    {
        Directory = Path.GetFullPath(directory);
        Common = Path.GetFullPath(SafeDeleteGit.Require(Directory, "rev-parse", "--path-format=absolute", "--git-common-dir"));
        SafeDeletePaths.NoLinks(Common);
        Trees = ReadTrees();
    }

    internal List<WorktreeEntry> ReadTrees()
    {
        var raw = SafeDeleteGit.Require(Directory, "worktree", "list", "--porcelain", "-z");
        var result = new List<WorktreeEntry>();
        foreach (var block in raw.Split("\0\0", StringSplitOptions.RemoveEmptyEntries))
        {
            var fields = block.Split('\0');
            var path = fields.Single(f => f.StartsWith("worktree ", StringComparison.Ordinal))[9..];
            var head = fields.FirstOrDefault(f => f.StartsWith("HEAD ", StringComparison.Ordinal))?[5..];
            var branch = fields.FirstOrDefault(f => f.StartsWith("branch refs/heads/", StringComparison.Ordinal))?[18..];
            result.Add(new WorktreeEntry(path, head, branch, fields.Any(f => f.StartsWith("locked", StringComparison.Ordinal)), result.Count == 0));
        }
        return result;
    }

    /// <summary>
    /// The registered worktree at <paramref name="path"/>. One spelled differently counts only when the file system says
    /// both names are one directory: on a case-sensitive volume <c>tree</c> and <c>Tree</c> are two, and the
    /// refusal names both (DYD-1821).
    /// </summary>
    internal (WorktreeEntry? Tree, string? Refusal) TreeAt(string path)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        string Spelled(WorktreeEntry tree) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(tree.Path));
        if (Trees.FirstOrDefault(tree => Spelled(tree) == full) is { } exact) return (exact, null);
        if (Trees.FirstOrDefault(tree => string.Equals(Spelled(tree), full, StringComparison.OrdinalIgnoreCase)) is not { } near) return (null, null);
        if (PathContainment.OneDirectory(full, Spelled(near))) return (near, null);
        var there = System.IO.Directory.Exists(full) ? "it is a different directory" : "nothing is at the path you gave";
        return (null, $"{full} is not a registered worktree; {Spelled(near)} is, and {there}. Name it exactly");
    }

    internal string? SelectRemote(string? branch, string? requested)
    {
        var remotes = Remotes();
        var selected = requested;
        if (selected == null && branch != null)
        {
            var upstream = SafeDeleteGit.Read(Directory, "config", "--get", $"branch.{branch}.remote");
            if (upstream.Ok && upstream.Text.Trim() != ".") selected = upstream.Text.Trim();
        }
        if (selected == null)
        {
            if (remotes.Contains("origin")) selected = "origin";
            else if (remotes.Length == 1) selected = remotes[0];
            else if (remotes.Length > 1) throw new InvalidDataException("Ambiguous remote: select --remote explicitly");
        }
        if (selected != null && (!remotes.Contains(selected) || selected.StartsWith('-') || selected.Any(char.IsControl)))
            throw new InvalidDataException("Invalid or missing remote name");
        return selected;
    }

    internal string? RemoteOid(string remote, string branch)
    {
        var listing = RemoteGit.Require(RemoteGit.Ask(Directory, isolated: true, "ls-remote", "--symref", "--", remote, "HEAD", $"refs/heads/{branch}"), $"{remote} did not answer");
        var named = NamedHead(listing) ?? throw new InvalidDataException("Remote default branch is unknown; target retained");
        if (named == branch) throw new InvalidDataException(WorktreeEntry.OneLine($"Remote default branch is protected: {branch} can go once {remote} names another"));
        return listing.Split('\n').FirstOrDefault(line => line.EndsWith("\trefs/heads/" + branch, StringComparison.Ordinal))?.Split('\t')[0];
    }

    internal void Eligible(string? branch, WorktreeEntry? tree, SafeDeleteDependencies dependencies, bool dryRun, bool remoteChecked)
    {
        EligibleBranch(branch, tree, dependencies.T3, remoteChecked);
        if (tree == null) return;
        if (tree.IsMain) throw new InvalidDataException("Main worktree is protected");
        if (PathContainment.Within(Directory, tree.Path)) throw new InvalidDataException("Current worktree is protected");
        if (tree.Locked) throw new InvalidDataException("Locked worktree is protected");
        if (!System.IO.Directory.Exists(tree.Path)) throw new InvalidDataException("Missing/prunable worktree is not a complete snapshot");
        SafeDeletePaths.NoLinks(tree.Path);
        var actualCommon = SafeDeleteGit.Require(tree.Path, "rev-parse", "--path-format=absolute", "--git-common-dir");
        var actualTop = SafeDeleteGit.Require(tree.Path, "rev-parse", "--show-toplevel");
        SafeDeletePaths.NoLinks(Path.Combine(tree.Path, ".git"));
        if (!PathContainment.Same(actualCommon, Common) || !PathContainment.Same(actualTop, tree.Path))
            throw new InvalidDataException("Registered worktree administrative identity differs");
        if (dependencies.T3.Claim(tree.Path) is { } t3) throw new InvalidDataException(tree.LeftOver(t3.Reason));
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsWindows()) throw new InvalidDataException("No supported busy-worktree probe on this platform");
        if (!dryRun)
        {
            try
            {
                var busy = dependencies.FindUse(tree.Path);
                if (busy != null) throw new InvalidDataException(busy);
            }
            catch (ProbeStrandedException ex)
            {
                SafeDeleteGit.Read(Directory, "worktree", "lock", "--reason", $"dydo archive probe stranded at {ex.Probe}", tree.Path);
                throw new InvalidDataException($"Busy probe stranded; registered worktree locked. Recover {ex.Probe} to {tree.Path} before unlocking. {ex.Message}", ex);
            }
        }
    }

    /// <summary>
    /// The branches that are, or may be, this repository's default, each with what says so and how to change that: its own
    /// <c>init.defaultBranch</c>, a bare repository's HEAD and what its remotes' HEADs named last. When none of these tells, the
    /// user's <c>init.defaultBranch</c>, <c>main</c> and <c>master</c> count, as far as they exist here. Empty when nothing tells.
    /// </summary>
    internal IReadOnlyList<(string Branch, string Said)> DefaultBranches()
    {
        var told = new[]
        {
            (Branch: Configured("--local"), Said: "this repository's init.defaultBranch names it, and git config --local init.defaultBranch <name> changes that"),
            (Branch: BareHead(), Said: $"this bare repository's HEAD names it, and git --git-dir='{WorktreeEntry.OneLine(Common.Replace("'", "'\\''", StringComparison.Ordinal))}' symbolic-ref HEAD refs/heads/<name> changes that"),
        }.Where(known => Here(known.Branch)).Select(known => (known.Branch!, known.Said)).Concat(RemoteHeads()).ToList();
        return told.Count > 0 ? told : [.. new[] { Configured(), "main", "master" }.Where(Here).Distinct().Select(name => (name!, $"if another branch is, {Tell}"))];
    }

    private bool Here(string? name) => name != null
        && (SafeDeleteGit.Ref(Directory, "refs/heads/" + name) != null || Remotes().Any(remote => Copy(remote, name) != null));

    private string? Copy(string remote, string branch) => SafeDeleteGit.Ref(Directory, $"refs/remotes/{remote}/{branch}");

    private string[]? _remotes;

    private string[] Remotes() => _remotes ??= SafeDeleteGit.Remotes(args => SafeDeleteGit.Read(Directory, args));

    private string? Configured(params string[] scope) =>
        SafeDeleteGit.Read(Directory, ["config", .. scope, "--get", "init.defaultBranch"]) is { Ok: true } value && value.Text.Trim().Length > 0 ? value.Text.Trim() : null;

    private string? BareHead()
    {
        const string heads = "refs/heads/";
        if (SafeDeleteGit.Read(Common, "rev-parse", "--is-bare-repository").Text.Trim() != "true") return null;
        var head = SafeDeleteGit.Read(Common, "symbolic-ref", "-q", "HEAD").Text.Trim();
        return head.StartsWith(heads, StringComparison.Ordinal) ? head[heads.Length..] : null;
    }

    // A remote's HEAD whose branch is gone says nothing.
    private IEnumerable<(string Branch, string Said)> RemoteHeads()
    {
        const string remotes = "refs/remotes/";
        foreach (var line in SafeDeleteGit.Require(Directory, "for-each-ref", "--format=%(refname) %(symref)", remotes).Split('\n'))
            if (line.Split(' ') is [var name, { Length: > 0 } target] && name.EndsWith("/HEAD", StringComparison.Ordinal)
                && target.StartsWith(name[..^4], StringComparison.Ordinal) && SafeDeleteGit.Ref(Directory, target) != null)
            {
                var remote = WorktreeEntry.OneLine(name[remotes.Length..^5]);
                yield return (target[(name.Length - 4)..], $"{remote} named it when it was last asked, and git fetch {remote}, then git remote set-head {remote} --auto asks again; git remote set-head {remote} --delete drops it when {remote} names none or is gone");
            }
    }

    /// <summary>
    /// Why <paramref name="branch"/> is, or may be, the default of a remote other than <paramref name="asked"/>, which answers for
    /// itself, and what to do about that, or null. Each is asked now: what it named before can be out of date. One that does
    /// not answer, or names none, counts when it has the branch as far as is known here.
    /// </summary>
    internal (string Why, string Advice)? DefaultElsewhere(string branch, string? asked)
    {
        foreach (var remote in Remotes().Where(remote => remote != asked))
        {
            if (!_heads.TryGetValue(remote, out var head))
                _heads[remote] = head = RemoteGit.Ask(Directory, isolated: true, "ls-remote", "--symref", "--", remote, "HEAD");
            var (named, of) = (NamedHead(head.Text), $"it may be the default branch of {remote}, which");
            if (string.Equals(named, branch, PathContainment.Comparison))
                return ($"it is the default branch of {remote}", $"it can go once {remote} names another");
            var had = Copy(remote, branch) != null;
            var mayHave = had || !head.Ok && !(TakesAll(remote) && DefaultKnown(remote));
            if (named != null || !mayHave)
                continue;
            if (!head.Ok)
                return ($"{of} did not answer ({head.ErrorLine})", $"run this again when it does, or, if it is gone, git remote remove {remote}"
                    + (had || !TakesAll(remote) ? "" : $", or name its default, if that has a copy here: git remote set-head {remote} <branch>"));
            // The repository's own word settles what the remote leaves open.
            if (!Here(Configured("--local")))
                return ($"{of} names none", Tell);
        }
        return null;
    }

    private readonly Dictionary<string, GitResult> _heads = [];

    // Git names a remote's HEAD here once it has fetched the branch that is its default. Until then, or when a fetch takes only
    // some branches, its default may be one that has no copy.
    private bool DefaultKnown(string remote) => SafeDeleteGit.Read(Directory, "rev-parse", "--verify", "--quiet", $"refs/remotes/{remote}/HEAD").Ok;

    private bool TakesAll(string remote)
    {
        var settings = SafeDeleteGit.Read(Directory, "config", "--get-all", $"remote.{remote}.fetch").Text.Split('\n');
        return settings.Any(spec => spec.StartsWith("+refs/heads/*:", StringComparison.Ordinal) || spec.StartsWith("refs/heads/*:", StringComparison.Ordinal))
            && !settings.Any(spec => spec.StartsWith('^'));
    }

    // "ref: refs/heads/main<TAB>HEAD" names the default; a remote answering without it names none.
    private static string? NamedHead(string listing) =>
        listing.Split('\n').FirstOrDefault(line => line.StartsWith("ref: refs/heads/", StringComparison.Ordinal) && line.EndsWith("\tHEAD", StringComparison.Ordinal))?["ref: refs/heads/".Length..^5];

    private const string Tell = "say which one is the default with git config --local init.defaultBranch <name>";

    private void EligibleBranch(string? branch, WorktreeEntry? tree, ISafeDeleteT3Policy t3, bool remoteChecked)
    {
        if (branch == null) return;
        var mainBranch = Trees.FirstOrDefault(t => t.IsMain)?.Branch;
        SafeDeleteGit.BranchName(Directory, branch);
        CheckLocalBranchSpelling(branch);
        if (SafeDeleteGit.Read(Directory, "symbolic-ref", "-q", "refs/heads/" + branch).Ok)
            throw new InvalidDataException("Symbolic local branch refs are unsupported");
        if (string.Equals(branch, mainBranch, PathContainment.Comparison)) throw new InvalidDataException("The main checkout's branch is protected");
        var defaults = DefaultBranches();
        var naming = defaults.Where(known => string.Equals(branch, known.Branch, PathContainment.Comparison)).Select(known => known.Said).ToList();
        if (naming.Count > 0)
            throw new InvalidDataException($"Local default branch is protected: {WorktreeEntry.OneLine(branch)} is or may be the default; {string.Join("; ", naming)}");
        // The remote's own answer protects its default when this branch goes there too.
        if (defaults.Count == 0 && !remoteChecked)
            throw new InvalidDataException($"Which branch is the default cannot be told, so none is archived; {Tell}");
        if (Trees.FirstOrDefault(t => string.Equals(t.Branch, branch, PathContainment.Comparison) && (tree == null || !PathContainment.Same(t.Path, tree.Path))) is { } holder)
            throw new InvalidDataException(T3Worktrees.Owns(t3, holder, holder.Path) ? T3Worktrees.Holds(branch, holder.Path) : "Branch is checked out elsewhere");
    }

    private void CheckLocalBranchSpelling(string branch)
    {
        var name = "refs/heads/" + branch;
        var matches = SafeDeleteGit.Require(Directory, "for-each-ref", "--format=%(refname)", "refs/heads")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries).Where(value => value.Equals(name, PathContainment.Comparison)).ToArray();
        if (matches.Length > 1 || (matches.Length == 1 && matches[0] != name)
            || (matches.Length == 0 && SafeDeleteGit.Ref(Directory, name) != null))
            throw new InvalidDataException("Ambiguous local branch spelling; use the exact canonical ref name");
    }

    /// <summary>The file or folder that says a merge, of notes too, a rebase, bisect or other Git command is under way, or null.</summary>
    internal static string? InProgress(string gitDirectory) =>
        new[] { "MERGE_HEAD", "CHERRY_PICK_HEAD", "REVERT_HEAD", "REBASE_HEAD", "BISECT_START", "rebase-merge", "rebase-apply", "sequencer", "NOTES_MERGE_REF", "index.lock", "HEAD.lock" }
            .FirstOrDefault(name => File.Exists(Path.Combine(gitDirectory, name)) || System.IO.Directory.Exists(Path.Combine(gitDirectory, name)));

    internal static void SupportedState(string cwd)
    {
        if (SafeDeleteGit.Require(cwd, "rev-parse", "--is-shallow-repository") != "false") throw new InvalidDataException("Shallow history is unsupported");
        var gitDirectory = SafeDeleteGit.Require(cwd, "rev-parse", "--absolute-git-dir");
        SafeDeletePaths.NoLinks(gitDirectory);
        foreach (var name in new[] { "objects/info/alternates", "objects/info/http-alternates", "shallow", "info/grafts" })
        {
            var path = SafeDeleteGit.Require(cwd, "rev-parse", "--path-format=absolute", "--git-path", name);
            if (File.Exists(path)) throw new InvalidDataException($"Borrowed/incomplete object history is unsupported: {name}");
        }
        if (SafeDeleteGit.Read(cwd, "config", "--get", "extensions.partialClone").Ok
            || SafeDeleteGit.Read(cwd, "config", "--get-regexp", "remote\\..*\\.promisor").Ok)
            throw new InvalidDataException("Partial clone/promisor object history is unsupported");
        if (InProgress(gitDirectory) is { } operation) throw new InvalidDataException($"In-progress Git operation is unsupported: {operation}");
        foreach (var key in new[] { "core.sparseCheckout", "core.splitIndex" })
            if (SafeDeleteGit.Read(cwd, "config", "--bool", "--get", key).Text.Trim() == "true") throw new InvalidDataException($"Unsupported {key}; expand the index first");
        if (SafeDeleteGit.Require(cwd, "for-each-ref", "--format=%(refname)", "refs/replace").Length > 0)
            throw new InvalidDataException("Replace refs require independent preservation and are unsupported");
    }
}
