namespace DynaDocs.Tests.Docs;

using System.Text;
using DynaDocs.Services;
using DynaDocs.Tests.Integration.GuardHook;

internal sealed class DocsCase : IDisposable
{
    public const string Config =
        """{"version":1,"structure":{"root":"dydo"},"scanExclude":["_system/.local/","agents/"]}""";

    public const string Hub = "---\narea: general\ntype: hub\n---\n\n# Index\n\nThe hub.\n";

    public const string OffLimits = "---\ntype: config\n---\n\n# Files Off-Limits\n\n```\n.env*\n```\n";

    public const string Guide = "---\narea: guides\ntype: guide\n---\n";

    private readonly string _original = Environment.CurrentDirectory;
    private readonly DocsIsolation? _isolation;

    public DocsCase(string config = Config)
        : this(initialised: false)
    {
        try
        {
            Directory.CreateDirectory(Path.Combine(Root, "dydo", "_system"));
            File.WriteAllText(Path.Combine(Root, "dydo.json"), config);
            Write("index.md", Hub);
            Write("files-off-limits.md", OffLimits);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private DocsCase(bool initialised)
    {
        Scratch = FixtureRoot.CreateFolder("dydo-docs-");
        Root = Path.Combine(Scratch, "project");
        try
        {
            _isolation = new DocsIsolation(Scratch);
            Directory.CreateDirectory(Root);
            Environment.CurrentDirectory = Root;
            if (initialised) Expect(0, "init", "none");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public static DocsCase Initialised() => new(initialised: true);

    public DocsIsolation Isolation => _isolation!;

    public string Scratch { get; }

    public string Root { get; }

    public string Docs => Path.Combine(Root, "dydo");

    public string Write(string docsPath, string text) => WriteFile(Path.Combine("dydo", docsPath), text);

    public string WriteFile(string projectPath, string text, Encoding? encoding = null)
    {
        var path = At(projectPath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text, encoding ?? new UTF8Encoding(false));
        return path;
    }

    public string At(string projectPath) =>
        Path.Combine(Root, OperatingSystem.IsWindows() ? projectPath.Replace('/', '\\') : projectPath);

    public string Doc(string docsPath) => At(Path.Combine("dydo", docsPath));

    public string Read(string docsPath) => File.ReadAllText(Doc(docsPath));

    public bool Exists(string docsPath) => File.Exists(Doc(docsPath));

    public (int Code, string Output) Run(params string[] args)
    {
        var (code, stdout, stderr) = DydoCli.Run(args);
        return (code, stdout + stderr);
    }

    public (int Code, string Output) Expect(int code, params string[] args)
    {
        var result = Run(args);
        Assert.True(result.Code == code, $"dydo {string.Join(' ', args)}: exit {result.Code}, expected {code}\n{result.Output}");
        return result;
    }

    public SortedDictionary<string, string> Snapshot() => new(
        Directory.GetFiles(Root, "*", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}.git{Path.DirectorySeparatorChar}"))
            .ToDictionary(path => Path.GetRelativePath(Root, path), path => Convert.ToBase64String(File.ReadAllBytes(path))),
        StringComparer.Ordinal);

    public string Repository(string relative, params string[] init)
    {
        var folder = Directory.CreateDirectory(At(relative)).FullName;
        GitIn(folder, ["init", "-q", .. init]);
        GitIn(folder, "-c", "user.name=Test", "-c", "user.email=test@example.com", "-c", "commit.gpgsign=false",
            "commit", "-q", "--allow-empty", "-m", "seed");
        return folder;
    }

    public string Submodule(string relative)
    {
        var source = Repository(Path.Combine(Scratch, "library"));
        Repository(".");
        GitIn(Root, "-c", "protocol.file.allow=always", "submodule", "add", "-q", source, relative);
        return At(relative);
    }

    public string LinkedWorktree(string relative)
    {
        File.AppendAllText(At(".gitignore"), $"dydo.json\ndydo/\n{relative}/\n");
        Repository(".");
        Git("worktree", "add", "-q", "-b", "side", At(relative));
        return At(relative);
    }

    public void Publish() => Publish(Root, Path.Combine(Scratch, "origin.git"));

    public void Publish(string tree, string origin)
    {
        var hooks = Directory.CreateDirectory(Path.Combine(Scratch, "no-hooks")).FullName;
        GitIn(Scratch, "init", "-q", "--bare", "-b", "master", origin);
        GitIn(tree, "init", "-q", "-b", "feature");
        GitIn(tree, "config", "user.name", "Test");
        GitIn(tree, "config", "user.email", "test@example.com");
        GitIn(tree, "config", "commit.gpgsign", "false");
        GitIn(tree, "config", "core.hooksPath", hooks);
        File.AppendAllText(Path.Combine(tree, ".gitignore"), "dydo/_system/.local/\ndydo/agents/\n");
        GitIn(tree, "add", "-A");
        GitIn(tree, "commit", "-q", "-m", "seed");
        GitIn(tree, "remote", "add", "origin", origin);
        GitIn(tree, "push", "-q", "-u", "origin", "feature");
        Integration.PushedRepository.AddTarget(tree);
    }

    public void Commit(string message)
    {
        Git("add", "-A");
        Git("commit", "-q", "-m", message);
    }

    public void Push(string message)
    {
        Commit(message);
        Git("push", "-q");
    }

    public GitResult GitIn(string directory, params string[] args) => Isolation.Run(directory, args);

    public GitResult Git(params string[] args) => GitIn(Root, args);

    public void Dispose()
    {
        Environment.CurrentDirectory = _original;
        _isolation?.Dispose();
        LinkSafeDelete.DeleteTree(Scratch);
    }
}
