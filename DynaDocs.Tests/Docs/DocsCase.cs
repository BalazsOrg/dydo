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

    public DocsCase(string config = Config, string name = "project")
    {
        Scratch = FixtureRoot.CreateFolder("dydo-docs-");
        Root = Path.Combine(Scratch, name);
        Directory.CreateDirectory(Path.Combine(Root, "dydo", "_system"));
        File.WriteAllText(Path.Combine(Root, "dydo.json"), config);
        Write("index.md", Hub);
        Write("files-off-limits.md", OffLimits);
        Environment.CurrentDirectory = Root;
    }

    private DocsCase(bool initialised)
    {
        Scratch = FixtureRoot.CreateFolder("dydo-docs-");
        Root = Directory.CreateDirectory(Path.Combine(Scratch, "project")).FullName;
        Environment.CurrentDirectory = Root;
        try
        {
            if (initialised) Expect(0, "init", "none");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public static DocsCase Initialised() => new(initialised: true);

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

    public void Publish()
    {
        var origin = Path.Combine(Scratch, "origin.git");
        var hooks = Directory.CreateDirectory(Path.Combine(Scratch, "no-hooks")).FullName;
        Git(Scratch, "init", "-q", "--bare", "-b", "master", origin);
        Git(Root, "init", "-q", "-b", "feature");
        Git(Root, "config", "user.name", "Test");
        Git(Root, "config", "user.email", "test@example.com");
        Git(Root, "config", "commit.gpgsign", "false");
        Git(Root, "config", "core.hooksPath", hooks);
        File.WriteAllText(Path.Combine(Root, ".gitignore"), "dydo/_system/.local/\ndydo/agents/\n");
        Commit("seed");
        Git(Root, "remote", "add", "origin", origin);
        Git(Root, "push", "-q", "-u", "origin", "feature");
    }

    public void Commit(string message)
    {
        Git(Root, "add", "-A");
        Git(Root, "commit", "-q", "-m", message);
    }

    public void Push(string message)
    {
        Commit(message);
        Git(Root, "push", "-q");
    }

    public static GitResult Git(string directory, params string[] args)
    {
        var result = GitRunner.Run(directory, args);
        Assert.True(result.Ok, $"git {string.Join(' ', args)}: {result.Error}");
        return result;
    }

    public void Dispose()
    {
        Environment.CurrentDirectory = _original;
        LinkSafeDelete.DeleteTree(Scratch);
    }
}
