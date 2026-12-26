namespace DynaDocs.Tests.Integration.GuardRoutes;

using DynaDocs.Services;
using DynaDocs.Tests.Docs;

/// <summary>
/// One <c>dydo pr-ready</c> row (dydo/reference/dydo-commands-delivery.md): a dydo project of its own,
/// committed on <c>feature</c> and pushed with <c>-u</c> to a local bare origin, with the working
/// directory at the project. The command runs through the registered command tree, as an agent's
/// <c>dydo pr-ready</c> does. <see cref="DocsCase"/> allocates it under the clean fixture root and swaps
/// HOME, git's global and system config and every <c>GIT_*</c> variable for the row; nothing of the
/// fixture's own is added to <c>.gitignore</c>, so what git ignores is what the project says.
/// </summary>
internal sealed class GuardRoutesPrReadyCase : IDisposable
{
    public const string StaleWarning = "update it or state it still holds";

    private readonly DocsCase _docs;
    private readonly string? _savedCeiling = Environment.GetEnvironmentVariable("GIT_CEILING_DIRECTORIES");

    public GuardRoutesPrReadyCase(bool initialised = false, Action<DocsCase>? before = null)
    {
        _docs = initialised ? DocsCase.Initialised() : new DocsCase();
        try
        {
            before?.Invoke(_docs);
            Publish();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public DocsCase Docs => _docs;

    public string Tree => _docs.Root;

    public string Scratch => _docs.Scratch;

    public string Origin => Path.Combine(Scratch, "origin.git");

    /// <summary>
    /// A project whose <c>dydo/reference/auth.md</c> explains <c>Services/Auth/**</c>, with local
    /// <c>origin/HEAD</c> naming <c>origin/base</c> at the seed and a local branch <c>seed</c> there.
    /// </summary>
    public static GuardRoutesPrReadyCase Explained()
    {
        var row = new GuardRoutesPrReadyCase(before: docs =>
        {
            docs.WriteFile("Services/Auth/Login.cs", "seed");
            docs.WriteFile("Services/Other.cs", "seed");
            docs.Write("reference/auth.md",
                "---\narea: reference\ntype: reference\nexplains: Services/Auth/**\n---\n\n# Authentication\n\nThe login flow.\n");
        });
        try
        {
            row.Git(row.Tree, "branch", "seed");
            row.Git(row.Tree, "update-ref", "refs/remotes/origin/base", "HEAD");
            row.Git(row.Tree, "symbolic-ref", "refs/remotes/origin/HEAD", "refs/remotes/origin/base");
        }
        catch
        {
            row.Dispose();
            throw;
        }
        return row;
    }

    /// <summary><c>dydo &lt;args&gt;</c> from the current working directory.</summary>
    public PrReadyRun Run(params string[] args)
    {
        var (code, stdout, stderr) = DydoCli.Run(args);
        return new PrReadyRun(code, stdout, stderr);
    }

    /// <summary><c>dydo &lt;args&gt;</c> with the working directory at <paramref name="directory"/>.</summary>
    public PrReadyRun RunIn(string directory, params string[] args)
    {
        var saved = Environment.CurrentDirectory;
        Environment.CurrentDirectory = directory;
        try
        {
            return Run(args);
        }
        finally
        {
            Environment.CurrentDirectory = saved;
        }
    }

    /// <summary><c>dydo &lt;args&gt;</c> with a PATH that names one empty folder.</summary>
    public PrReadyRun RunWithoutGit(params string[] args)
    {
        var saved = Environment.GetEnvironmentVariable("PATH");
        Environment.SetEnvironmentVariable("PATH", Directory.CreateDirectory(Path.Combine(Scratch, "no-programs")).FullName);
        try
        {
            return Run(args);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", saved);
        }
    }

    public GitResult Git(string directory, params string[] args) => _docs.GitIn(directory, args);

    /// <summary>git without the success assertion, for a read that may fail.</summary>
    public GitResult TryGit(string directory, params string[] args) =>
        GitRunner.RunIsolated(directory, _docs.Isolation.Git, args);

    public string Write(string directory, string relative, string text)
    {
        var path = Path.Combine(directory, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    public void Commit(string directory, string message)
    {
        Git(directory, "add", "-A");
        Git(directory, "commit", "-q", "-m", message);
    }

    /// <summary>
    /// A second checkout of the origin's <c>feature</c>, tracking it, under the scratch folder. With
    /// <paramref name="target"/> false it has no <c>origin/HEAD</c>, so no base resolves there.
    /// </summary>
    public string Clone(string name, bool target = true)
    {
        var clone = Path.Combine(Scratch, name);
        Git(Scratch, "clone", "-q", "-b", "feature", Origin, clone);
        Identity(clone);
        if (target) Target(clone);
        return clone;
    }

    /// <summary>
    /// A repository of its own at <paramref name="relative"/> inside the project, committed on
    /// <c>main</c> and pushed with <c>-u</c> to a bare origin of its own: clean and pushed.
    /// </summary>
    public string NestedRepository(string relative)
    {
        var nested = Directory.CreateDirectory(Path.Combine(Tree, relative)).FullName;
        var origin = Path.Combine(Scratch, "nested-origin.git");
        Git(Scratch, "init", "-q", "--bare", "-b", "main", origin);
        Git(nested, "init", "-q", "-b", "main");
        Identity(nested);
        Write(nested, "readme.md", "nested\n");
        Commit(nested, "seed");
        Git(nested, "remote", "add", "origin", origin);
        Git(nested, "push", "-q", "-u", "origin", "main");
        return nested;
    }

    /// <summary>
    /// A folder no git work tree holds, whatever sits above the fixture root: git stops its search at
    /// the scratch folder. The product's git inherits the ceiling; the isolated self-check, which strips
    /// every inherited <c>GIT_*</c> variable, is given it explicitly before the row runs.
    /// </summary>
    public string OutsideGit()
    {
        var plain = Directory.CreateDirectory(Path.Combine(Scratch, "plain")).FullName;
        Environment.SetEnvironmentVariable("GIT_CEILING_DIRECTORIES", Scratch);
        var ceiling = new Dictionary<string, string>(_docs.Isolation.Git) { ["GIT_CEILING_DIRECTORIES"] = Scratch };
        Assert.False(GitRunner.RunIsolated(plain, ceiling, "rev-parse", "--is-inside-work-tree").Ok,
            $"{plain} should be outside every git work tree");
        return plain;
    }

    /// <summary>A body file outside the tree, so it is never one of the tree's files.</summary>
    public string Body(string text) => Write(Scratch, "body.md", text);

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("GIT_CEILING_DIRECTORIES", _savedCeiling);
        _docs.Dispose();
    }

    private void Publish()
    {
        Git(Scratch, "init", "-q", "--bare", "-b", "master", Origin);
        Git(Tree, "init", "-q", "-b", "feature");
        Identity(Tree);
        Commit(Tree, "seed");
        Git(Tree, "remote", "add", "origin", Origin);
        Git(Tree, "push", "-q", "-u", "origin", "feature");
        Target(Tree);
    }

    /// <summary>
    /// A local <c>origin/target</c> at HEAD, named by <c>origin/HEAD</c>: the merge target the token-limit
    /// gate compares against when no <c>--base</c> is passed (DYD-342). Without it pr-ready is not ready.
    /// </summary>
    private void Target(string tree)
    {
        Git(tree, "update-ref", "refs/remotes/origin/target", "HEAD");
        Git(tree, "symbolic-ref", "refs/remotes/origin/HEAD", "refs/remotes/origin/target");
    }

    private void Identity(string tree)
    {
        var hooks = Directory.CreateDirectory(Path.Combine(Scratch, "no-hooks")).FullName;
        Git(tree, "config", "user.name", "Test");
        Git(tree, "config", "user.email", "test@example.com");
        Git(tree, "config", "commit.gpgsign", "false");
        Git(tree, "config", "core.hooksPath", hooks);
    }
}
