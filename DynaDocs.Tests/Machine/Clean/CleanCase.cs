namespace DynaDocs.Tests.Machine.Clean;

using System.Globalization;
using DynaDocs.Commands;
using DynaDocs.Services;

/// <summary>
/// A repository for <c>dydo archive clean</c> on a scratch machine: a bare <c>origin</c>, a main checkout
/// pushed to it, and linked worktrees under <c>main/.claude/worktrees/</c>, the layout agents use.
/// The working directory is the main checkout, and every command runs through the registered
/// command line. T3's worktree root is <c>~/.t3/worktrees</c> under the scratch <c>HOME</c>.
/// </summary>
internal sealed class CleanCase : IDisposable
{
    public CleanCase(string objectFormat = "sha1")
    {
        Machine = new MachineIsolation("dydo-clean-");
        try
        {
            Root = Machine.Folder("repos");
            Origin = Path.Combine(Root, "origin.git");
            Main = Path.Combine(Root, "main");
            Hooks = Machine.Folder("no-hooks");
            Seed(objectFormat);
        }
        catch
        {
            Machine.Dispose();
            throw;
        }
    }

    public MachineIsolation Machine { get; }

    public string Root { get; } = "";

    public string Origin { get; } = "";

    public string Main { get; } = "";

    public string Hooks { get; } = "";

    public string T3Root => Path.Combine(Machine.Home, ".t3", "worktrees");

    public string ArchiveRoot => Path.Combine(Main, ".git", "dydo", "safe-delete-archive", ".uncommitted");

    /// <summary>Where the former <c>dydo clean</c> kept its entries; they stay there and stay restorable.</summary>
    public string FormerRoot => Path.Combine(Main, ".git", "dydo", "clean-archive");

    public static bool CanUseSha256()
    {
        var probe = DynaDocs.Tests.Integration.GuardHook.FixtureRoot.CreateFolder("dydo-sha256-");
        try
        {
            return GitRunner.Run(probe, "init", "--quiet", "--object-format=sha256").Ok;
        }
        finally
        {
            LinkSafeDelete.DeleteTree(probe);
        }
    }

    public (int Code, string Stdout, string Stderr) Clean(params string[] args) => DydoCli.Run(["archive", "clean", .. args]);

    public string AddWorktree(string branch, string? path = null)
    {
        path ??= Path.Combine(Main, ".claude", "worktrees", branch);
        Git(Main, "worktree", "add", "-q", "-b", branch, path);
        return path;
    }

    public static void Write(string root, string relativePath, string content) =>
        WriteBytes(root, relativePath, System.Text.Encoding.UTF8.GetBytes(content));

    public static void WriteBytes(string root, string relativePath, byte[] content)
    {
        var path = Path.Combine(root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
    }

    public static void Commit(string directory, string message)
    {
        Git(directory, "add", "-A");
        Git(directory, "commit", "-q", "-m", message);
    }

    public static GitResult Git(string directory, params string[] args)
    {
        var result = GitRunner.Run(directory, args);
        Assert.True(result.Ok, $"git {string.Join(' ', args)} failed: {result.Error}");
        return result;
    }

    public string Tip(string reference) => Git(Main, "rev-parse", reference).Text.Trim();

    public bool HasBranch(string branch) =>
        GitRunner.Run(Main, "rev-parse", "--verify", "--quiet", $"refs/heads/{branch}").Ok;

    /// <summary>A commit on the branch checked out in <paramref name="tree"/>, adding one file.</summary>
    public static void CommitFile(string tree, string file, string content)
    {
        Write(tree, file, content);
        Commit(tree, file);
    }

    /// <summary>Lands the branch's changes on origin's master as one squash commit from the main checkout.</summary>
    public void SquashIntoOriginMaster(string branch)
    {
        Git(Main, "merge", "-q", "--squash", branch);
        Git(Main, "commit", "-q", "-m", $"squash {branch}");
        Git(Main, "push", "-q", "origin", "master");
    }

    public List<string> ArchiveEntries() =>
        Directory.Exists(ArchiveRoot) ? [.. Directory.GetDirectories(ArchiveRoot).Order(StringComparer.Ordinal)] : [];

    public string MakeArchiveEntry(DateTime utc, string label, int bytes, bool former = false)
    {
        var path = Path.Combine(former ? FormerRoot : ArchiveRoot, utc.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture) + "-" + label);
        Directory.CreateDirectory(path);
        File.WriteAllBytes(Path.Combine(path, "tracked.patch"), new byte[bytes]);
        return path;
    }

    /// <summary>A submodule at tree/lib, cloned from a repository in scratch, committed and pushed by the tree.</summary>
    public string AddSubmodule(string tree)
    {
        var library = Path.Combine(Root, "lib-origin");
        if (!Directory.Exists(library))
        {
            Directory.CreateDirectory(library);
            Git(library, "init", "-q", "-b", "master");
            Configure(library);
            Write(library, "lib.txt", "library\n");
            Commit(library, "library");
        }

        Git(tree, "-c", "protocol.file.allow=always", "submodule", "-q", "add", library, "lib");
        Configure(Path.Combine(tree, "lib"));
        Commit(tree, "add the library");
        return Path.Combine(tree, "lib");
    }

    /// <summary>What somebody else can do to the worktree of the branch that <paramref name="tree"/>'s folder is named after while dydo is busy with it.</summary>
    public void Change(string tree, string change)
    {
        var branch = Path.GetFileName(tree);
        // What takes its place looks just like it, so only knowing which worktree it is can tell.
        var draft = File.Exists(Path.Combine(tree, "draft.txt")) ? File.ReadAllText(Path.Combine(tree, "draft.txt")) : null;
        switch (change)
        {
            case "given a file":
                Write(tree, "notes/important.txt", "only here\n");
                break;
            case "removed and added again":
                Git(Main, "worktree", "remove", "--force", tree);
                Git(Main, "worktree", "add", "-q", tree, branch);
                break;
            case "locked":
                Git(Main, "worktree", "lock", "--reason", "editing", tree);
                break;
            case "given a worktree inside":
                Git(Main, "worktree", "add", "-q", "-b", "inner", Path.Combine(tree, ".claude", "worktrees", "inner"));
                break;
            case "given a clone inside":
                Git(Root, "clone", "-q", Origin, Path.Combine(tree, "inside"));
                Write(tree, "inside/important.txt", "only here\n");
                break;
            case "moved away":
                Directory.Move(tree, tree + "-moved");
                break;
            case "replaced by a clone":
                Directory.Move(tree, tree + "-moved");
                Git(Root, "clone", "-q", "-b", branch, Main, tree);
                break;
            case "replaced by another worktree on its branch":
                Git(Main, "worktree", "move", tree, tree + "-moved");
                Git(Main, "worktree", "add", "-q", "--force", tree, branch);
                break;
            default:
                throw new ArgumentException(change);
        }
        if (draft != null && Directory.Exists(tree))
            Write(tree, "draft.txt", draft);
    }

    /// <summary>What must not change: the files at <paramref name="path"/>, git's inner ones included, the registrations and the branches.</summary>
    public string State(string path, string refs = "refs/heads") => string.Join("\n--\n", Files(path),
        string.Join("\n", Git(Main, "worktree", "list", "--porcelain").Text.Split("\n\n").Where(entry => refs == "refs/heads" || entry.Contains(refs, StringComparison.Ordinal))),
        Git(Main, "for-each-ref", refs).Text);

    public static string Files(string path)
    {
        if (!Directory.Exists(path))
            return File.Exists(path) ? File.ReadAllText(path) : "nothing there";
        return new DirectoryInfo(path).LinkTarget + "\n" + string.Join("\n", Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal).Select(file => $"{file} {Convert.ToBase64String(File.ReadAllBytes(file))}"));
    }

    /// <summary>Runs <c>dydo archive</c> and, once, <paramref name="action"/> when it reaches <paramref name="step"/>.</summary>
    public (int Code, string Stdout) RunAt(string step, string[] args, Action action)
    {
        var done = false;
        var dependencies = new SafeDeleteDependencies
        {
            Checkpoint = name =>
            {
                if (name != step || done)
                    return;
                done = true;
                action();
            },
        };
        var (code, stdout, _) = ConsoleCapture.All(() => CliParsing.Parse(ArchiveCommand.Create(Main, dependencies, Console.Out), args).Invoke());
        Assert.True(done, $"the run never reached {step}: {stdout}");
        return (code, stdout);
    }

    /// <summary>
    /// Puts a git on PATH that runs <paramref name="action"/> once, before the first call whose arguments match the shell pattern
    /// <paramref name="call"/>, and otherwise is the machine's own, which the action can call as <c>"$real"</c>.
    /// </summary>
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void WhenGitRuns(string call, string action)
    {
        var bin = Machine.Folder("bin");
        var script = Path.Combine(bin, "git");
        File.WriteAllText(script, $"#!/bin/sh\nreal='{Utils.InstalledProgram.Require("git")}'\ncase \" $* \" in {call}) [ -e '{script}.ran' ] || {{ touch '{script}.ran'; {action}; }} ;; esac\nexec \"$real\" \"$@\"\n");
        File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Machine.Set("PATH", bin + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"));
    }

    /// <summary>Every object in the store, one "id type size" line each, sorted; packing changes no line.</summary>
    public string[] AllObjects() =>
        [.. Git(Main, "cat-file", "--batch-all-objects", "--batch-check").Text
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Order(StringComparer.Ordinal)];

    /// <summary>The line dydo archive clean printed for <paramref name="tree"/>.</summary>
    public static string LineFor(string stdout, string tree) =>
        Assert.Single(stdout.Split('\n', StringSplitOptions.TrimEntries), line => line.Contains(tree, StringComparison.Ordinal));

    public void Dispose() => Machine.Dispose();

    private void Seed(string objectFormat)
    {
        Directory.CreateDirectory(Main);
        Git(Root, "init", "-q", "--bare", "-b", "master", $"--object-format={objectFormat}", Origin);
        Git(Main, "init", "-q", "-b", "master", $"--object-format={objectFormat}");
        // No auto maintenance: on Linux it detaches and holds objects/maintenance.lock after the command returns.
        Git(Origin, "config", "gc.auto", "0");
        Configure(Main);
        File.WriteAllText(Path.Combine(Main, ".gitignore"), ".claude/worktrees/\n.claude/skills/\nnode_modules/\nbin/\ndydo/agents/\n");
        File.WriteAllText(Path.Combine(Main, "readme.md"), "hello\n");
        File.WriteAllBytes(Path.Combine(Main, "logo.bin"), [0, 1, 2, 3, 0, 255]);
        Commit(Main, "seed");
        Git(Main, "remote", "add", "origin", Origin);
        Git(Main, "push", "-q", "-u", "origin", "master");
        Git(Main, "remote", "set-head", "origin", "master");
        Environment.CurrentDirectory = Main;
    }

    private void Configure(string repository)
    {
        Git(repository, "config", "user.name", "Test");
        Git(repository, "config", "user.email", "test@example.com");
        Git(repository, "config", "commit.gpgsign", "false");
        Git(repository, "config", "gc.auto", "0");
        Git(repository, "config", "maintenance.auto", "false");
        Git(repository, "config", "core.hooksPath", Hooks);
    }
}
