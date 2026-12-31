namespace DynaDocs.Tests.Integration.GuardRoutes;

using DynaDocs.Services;
using DynaDocs.Tests.Docs;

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

    public PrReadyRun Run(params string[] args)
    {
        var (code, stdout, stderr) = DydoCli.Run(args);
        return new PrReadyRun(code, stdout, stderr);
    }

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

    public string Clone(string name, bool target = true)
    {
        var clone = Path.Combine(Scratch, name);
        Git(Scratch, "clone", "-q", "-b", "feature", Origin, clone);
        Identity(clone);
        if (target) Target(clone);
        return clone;
    }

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

    public string OutsideGit()
    {
        var plain = Directory.CreateDirectory(Path.Combine(Scratch, "plain")).FullName;
        Environment.SetEnvironmentVariable("GIT_CEILING_DIRECTORIES", Scratch);
        var ceiling = new Dictionary<string, string>(_docs.Isolation.Git) { ["GIT_CEILING_DIRECTORIES"] = Scratch };
        Assert.False(GitRunner.RunIsolated(plain, ceiling, "rev-parse", "--is-inside-work-tree").Ok,
            $"{plain} should be outside every git work tree");
        return plain;
    }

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
