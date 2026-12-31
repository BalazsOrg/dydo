namespace DynaDocs.Tests.Integration.Archive;

using DynaDocs.Services;
using DynaDocs.Tests.Integration.GuardHook;

internal sealed class ArchiveHost : IDisposable
{
    internal static readonly string[] Cleared =
    [
        "XDG_CONFIG_HOME", "XDG_CONFIG_DIRS", "XDG_DATA_HOME", "XDG_STATE_HOME", "XDG_CACHE_HOME",
        "GH_REPO", "GH_HOST", "GH_TOKEN", "GH_ENTERPRISE_TOKEN", "GITHUB_TOKEN", "GITHUB_ENTERPRISE_TOKEN",
        "BASH_ENV", "ENV", "CDPATH", "SSH_AUTH_SOCK", "SSH_ASKPASS", "T3CODE_HOME",
        "http_proxy", "https_proxy", "HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "all_proxy", "NO_PROXY", "no_proxy",
    ];

    private readonly HostIsolation _homes;

    public ArchiveHost(string parent)
    {
        if (parent.Contains(Path.PathSeparator))
            throw new InvalidOperationException(
                $"the fixture folder {parent} holds '{Path.PathSeparator}', which a PATH entry cannot; run the tests with a temp folder without it");
        if (parent.Replace('\\', '/').Contains("/.t3/worktrees/", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"the fixture folder {parent} sits under a /.t3/worktrees/ folder, whose worktrees dydo retains; run the tests with a temp folder outside it");
        var git = MachineGit(FindOnPath(OperatingSystem.IsWindows() ? "git.exe" : "git", Environment.GetEnvironmentVariable("PATH"))
            ?? throw new InvalidOperationException("no git on the test host's PATH"));

        _homes = new HostIsolation(parent);
        try
        {
            Directory.CreateDirectory(Bin);
            Directory.CreateDirectory(Remotes);
            Directory.CreateDirectory(GitHubState);
            Directory.CreateDirectory(Path.Combine(Scratch, "gh-config"));
            Directory.CreateDirectory(NoHooks);
            Directory.CreateDirectory(Path.GetDirectoryName(RealGit)!);
            File.CreateSymbolicLink(RealGit, git);
            WriteScript("git", GitScript);
            WriteScript("gh", FakeGitHub.Script);
            WriteScript("fake-ssh", SshScript);
            GitHub = new FakeGitHub(GitHubState);
            WriteGitConfig();
        }
        catch
        {
            Dispose();
            throw;
        }

        var variables = new Dictionary<string, string?>(_homes.Variables)
        {
            ["PATH"] = Bin,
            ["GH_CONFIG_DIR"] = Path.Combine(Scratch, "gh-config"),
            ["SHELL"] = "/bin/sh",
        };
        foreach (var name in Cleared)
            variables[name] = null;
        Variables = variables;
    }

    public string Scratch => _homes.Scratch;

    public string Home => _homes.Home;

    public string Bin => Path.Combine(Scratch, "bin");

    public string RealGit => Path.Combine(Scratch, "real-git", "git");

    public string Remotes => Path.Combine(Scratch, "remotes");

    public string FakeSsh => Path.Combine(Bin, "fake-ssh");

    public string SshLog => Path.Combine(Bin, "ssh.log");

    public string RivalPush => Path.Combine(Bin, "rival");

    public FakeGitHub GitHub { get; } = null!;

    public IReadOnlyDictionary<string, string?> Variables { get; } = new Dictionary<string, string?>();

    private string GitHubState => Path.Combine(Scratch, "gh");

    private string NoHooks => Path.Combine(Scratch, "no-hooks");

    public static string? FindOnPath(string name, string? path) =>
        (path ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(folder => Path.Combine(folder, name))
            .FirstOrDefault(File.Exists);

    public void Dispose() => _homes.Dispose();

    private static string MachineGit(string found)
    {
        var wrapped = Path.Combine(Path.GetDirectoryName(found)!, "..", "real-git", Path.GetFileName(found));
        return File.Exists(wrapped) ? new FileInfo(wrapped).ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? wrapped : found;
    }

    private void WriteScript(string name, string text)
    {
        var path = Path.Combine(Bin, name);
        File.WriteAllText(path, text.ReplaceLineEndings("\n"));
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private void WriteGitConfig()
    {
        var file = Path.Combine(Home, ".gitconfig");
        foreach (var (key, value) in new[]
        {
            ("user.name", "Archive Test"), ("user.email", "archive-test@example.invalid"),
            ("init.defaultBranch", "main"), ("commit.gpgsign", "false"), ("tag.gpgsign", "false"),
            ("core.autocrlf", "false"), ("core.hooksPath", NoHooks), ("gc.auto", "0"),
            ("maintenance.auto", "false"), ("advice.detachedHead", "false"),
        })
        {
            var result = GitRunner.RunIsolated(Scratch, new Dictionary<string, string>(), "config", "--file", file, key, value);
            if (!result.Ok) throw new InvalidOperationException($"git config {key} failed: {result.Error}");
        }
    }

    private const string GitScript = """
        #!/bin/sh
        GIT_CONFIG_NOSYSTEM=1 GIT_ATTR_NOSYSTEM=1 exec "${0%/*}/../real-git/git" "$@"
        """;

    private const string SshScript = """
        #!/bin/sh
        bin=${0%/*}
        if [ "$#" -ne 2 ]; then echo "fake ssh: expected <host> <command>" >&2; exit 97; fi
        host=${1#*@}
        last=$2
        printf '%s\n' "$last" >> "$bin/ssh.log"
        service=${last%% *}
        repo=${last#* }
        repo=${repo#\'}
        repo=${repo%\'}
        repo=${repo#/}
        case "$service" in
          git-upload-pack|git-receive-pack) ;;
          *) echo "fake ssh: refused $last" >&2; exit 97 ;;
        esac
        case "$host/$repo" in
          *..*|/*|*/|.*) echo "fake ssh: refused $host/$repo" >&2; exit 97 ;;
        esac
        served=$bin/../remotes/$host/$repo
        if [ "$service" = git-receive-pack ] && [ -f "$bin/rival" ] && [ ! -f "$bin/rival.done" ]; then
          : > "$bin/rival.done"
          read -r rival_ref rival_oid < "$bin/rival"
          git --git-dir="$served" update-ref "$rival_ref" "$rival_oid" || exit 97
        fi
        exec git "${service#git-}" "$served"
        """;
}
