namespace DynaDocs.Tests.Integration.Archive;

using DynaDocs.Commands;
using DynaDocs.Services;
using DynaDocs.Tests.Integration.GuardHook;

public abstract class ArchiveCaseBase : IntegrationTestBase, IAsyncLifetime
{
    private readonly Dictionary<string, string?> _saved = [];
    private ArchiveHost? _host;

    protected ArchiveCaseBase() : base(FixtureRoot.Path)
    {
    }

    private protected ArchiveHost Host => _host ?? throw new InvalidOperationException("The case has not started.");

    private protected FakeGitHub GitHub => Host.GitHub;

    protected string ArchiveRoot => Path.Combine(TestDir, ".git", "dydo", "safe-delete-archive");

    public Task InitializeAsync()
    {
        Skip.If(OperatingSystem.IsWindows(), "The case's git, gh and ssh are scripts /bin/sh starts, which Windows cannot; "
            + "dydo archive is not tested on Windows (Balázs, 16 December 2026)");
        var foreign = FixtureRoot.ConfigsDeciding(TestDir).Union(FixtureRoot.ConfigsDeciding(Environment.CurrentDirectory)).ToList();
        Assert.True(foreign.Count == 0, $"A dydo.json above the case's checkout would decide it: {string.Join(", ", foreign)}");

        _host = new ArchiveHost(FixtureRoot.Path);
        foreach (var (name, value) in _host.Variables)
        {
            _saved.TryAdd(name, Environment.GetEnvironmentVariable(name));
            Environment.SetEnvironmentVariable(name, value);
        }
        try
        {
            Git("init", "-b", "main");
            ConfigSourcesIn(TestDir);
            Commit("README.md", "seed\n", "seed");
        }
        catch
        {
            DisposeAsync().GetAwaiter().GetResult();
            throw;
        }
        return Task.CompletedTask;
    }

    private protected List<string> ConfigSourcesIn(string directory)
    {
        var sources = new List<string>();
        foreach (var result in new[]
        {
            GitRunner.Run(directory, "config", "--list", "--show-origin"),
            GitRunner.RunIsolated(directory, new Dictionary<string, string>(), "config", "--list", "--show-origin"),
        })
        {
            if (!result.Ok) throw new InvalidOperationException($"git config --list failed in {directory}: {result.Error}");
            foreach (var line in result.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var origin = line.Split('\t')[0];
                var file = origin.StartsWith("file:", StringComparison.Ordinal)
                    ? Path.GetFullPath(Path.Combine(directory, origin["file:".Length..]))
                    : null;
                if (file is null || !(Inside(file, Host.Scratch) || Inside(file, TestDir)))
                    throw new InvalidOperationException($"git in {directory} reads config from outside the case: {origin}");
                sources.Add(file);
            }
        }
        return [.. sources.Distinct()];
    }

    private static bool Inside(string path, string folder) =>
        path.StartsWith(Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal);

    public Task DisposeAsync()
    {
        if (Directory.Exists(TestDir))
            Environment.CurrentDirectory = TestDir;
        foreach (var (name, value) in _saved)
            Environment.SetEnvironmentVariable(name, value);
        _host?.Dispose();
        return Task.CompletedTask;
    }

    protected async Task<CommandResult> DydoAsync(params string[] args)
    {
        var (exit, stdout, stderr) = await ConsoleCapture.AllAsync(
            async () => await CliParsing.Parse(DydoRootCommand.Create(), args).InvokeAsync());
        return new CommandResult(exit, stdout, stderr);
    }

    protected async Task<CommandResult> DydoInAsync(string directory, params string[] args)
    {
        Environment.CurrentDirectory = directory;
        try
        {
            return await DydoAsync(args);
        }
        finally
        {
            Environment.CurrentDirectory = TestDir;
        }
    }

    private protected async Task<CommandResult> ArchiveWithAsync(SafeDeleteDependencies dependencies, params string[] args)
    {
        var (exit, stdout, stderr) = await ConsoleCapture.AllAsync(async () =>
            await CliParsing.Parse(ArchiveCommand.Create(TestDir, dependencies, Console.Out), args).InvokeAsync());
        return new CommandResult(exit, stdout, stderr);
    }

    protected void CollectGarbage()
    {
        Git("reflog", "expire", "--expire=now", "--all");
        Git("gc", "-q", "--prune=now");
    }

    protected string Targets() => TargetsIn(TestDir);

    protected static string TargetsIn(string repository) =>
        GitIn(repository, "for-each-ref", "--format=%(refname) %(objectname)") + "\n--\n" + GitIn(repository, "worktree", "list", "--porcelain");

    protected static List<string> PublishedIn(string repository)
    {
        var root = Path.Combine(GitIn(repository, "rev-parse", "--path-format=absolute", "--git-common-dir"), "dydo", "safe-delete-archive");
        return !Directory.Exists(root) ? [] :
            [.. Directory.EnumerateDirectories(root).Select(Path.GetFileName).Where(id => !id!.StartsWith('.')).Cast<string>()];
    }

    protected string Git(params string[] args) => GitIn(TestDir, args);

    protected static string GitIn(string directory, params string[] args)
    {
        var result = GitRunner.Run(directory, args);
        Assert.True(result.Ok, $"git {string.Join(' ', args)} failed in {directory}: {result.Error}");
        return result.Text.Trim();
    }

    protected string Commit(string file, string content, string message) => CommitIn(TestDir, file, content, message);

    protected static string CommitIn(string directory, string file, string content, string message)
    {
        var path = Path.Combine(directory, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        GitIn(directory, "add", "--", file);
        GitIn(directory, "commit", "-q", "-m", message);
        return GitIn(directory, "rev-parse", "HEAD");
    }

    protected string Branch(string name)
    {
        Git("switch", "-q", "-c", name);
        var tip = Commit($"{name}.txt", $"work on {name}\n", $"work on {name}");
        Git("switch", "-q", "main");
        return tip;
    }

    protected string Worktree(string branch)
    {
        var path = Path.Combine(Host.Scratch, "trees", branch);
        Git("worktree", "add", "-q", "-b", branch, path);
        CommitIn(path, $"{branch}.txt", $"work on {branch}\n", $"work on {branch}");
        return path;
    }

    protected string? Ref(string name) => RefIn(TestDir, name);

    private protected static string? RefIn(string directory, string name)
    {
        var lookup = GitRunner.Run(directory, "for-each-ref", "--format=%(refname) %(objectname)", "--", name);
        if (!lookup.Ok || lookup.Error.Length != 0)
            throw new InvalidOperationException($"git for-each-ref failed for {name} in {directory} (exit {lookup.ExitCode}): {lookup.Error}");

        var prefix = name + " ";
        var match = lookup.Text.Split('\n').SingleOrDefault(line => line.StartsWith(prefix, StringComparison.Ordinal));
        if (match == null)
            return null;
        var commit = GitRunner.Run(directory, "rev-parse", "--verify", match[prefix.Length..].Trim() + "^{commit}");
        if (!commit.Ok)
            throw new InvalidOperationException($"git rev-parse failed for {name} in {directory} (exit {commit.ExitCode}): {commit.Error}");
        return commit.Text.Trim();
    }

    protected List<string> ArchiveIds() => !Directory.Exists(ArchiveRoot) ? [] :
        [.. Directory.EnumerateDirectories(ArchiveRoot).Select(Path.GetFileName).Where(id => !id!.StartsWith('.')).Cast<string>()];

    protected string GitHubRemote(string name, string slug, string host = "github.com")
    {
        var bare = Path.Combine(Host.Remotes, host, slug + ".git");
        Directory.CreateDirectory(Path.GetDirectoryName(bare)!);
        GitIn(Host.Scratch, "init", "-q", "--bare", "-b", "main", bare);
        Git("remote", "add", name, $"git@{host}:{slug}.git");
        Git("config", "core.sshCommand", ShellQuoted(Host.FakeSsh));
        Git("config", "ssh.variant", "simple");
        ConfigSourcesIn(TestDir);
        foreach (var direction in new[] { "fetch", "push" })
        {
            var url = direction == "push" ? Git("remote", "get-url", "--push", "--all", name) : Git("remote", "get-url", "--all", name);
            if (url != $"git@{host}:{slug}.git")
                throw new InvalidOperationException($"remote {name} {direction}es to {url}, not the case's own git@{host}:{slug}.git; nothing was pushed");
        }
        Git("push", "-q", name, "main");
        return bare;
    }

    protected string State() =>
        Git("for-each-ref", "--format=%(refname) %(objectname)") + "\n--\n"
        + Git("worktree", "list", "--porcelain") + "\n--\n"
        + (Directory.Exists(ArchiveRoot) ? string.Join("\n", Directory.EnumerateFileSystemEntries(ArchiveRoot).Order()) : "no archive root");

    protected static Dictionary<string, string> Files(string folder) =>
        TreeState.Entries(new DirectoryInfo(folder)).OfType<FileInfo>()
            .ToDictionary(f => Path.GetRelativePath(folder, f.FullName),
                f => f.LinkTarget is { } target ? "link " + target : Convert.ToBase64String(File.ReadAllBytes(f.FullName)));

    private static string ShellQuoted(string path) => "'" + path.Replace("'", "'\\''") + "'";
}
