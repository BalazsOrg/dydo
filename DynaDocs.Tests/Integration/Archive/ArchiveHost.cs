namespace DynaDocs.Tests.Integration.Archive;

using DynaDocs.Services;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// Keeps the machine out of an archive case. <c>dydo archive</c> runs <c>git</c> (with every
/// <c>GIT_*</c> variable stripped, so git reads the user's config under HOME) and <c>gh</c>, both
/// found on PATH; git reaches a GitHub remote over ssh; and dydo's T3 policy reads T3CODE_HOME and
/// the user's <c>~/.t3</c>. A case gets scratch homes (<see cref="HostIsolation"/>), a scratch git
/// config, and a PATH of exactly one folder: the fake <c>gh</c>, the fake ssh a GitHub remote
/// names, and a <c>git</c> that runs the machine's git without its system config. Every variable that would reach git, gh, ssh, a shell
/// or a proxy is cleared, so no real remote, profile or token decides a row.
/// </summary>
internal sealed class ArchiveHost : IDisposable
{
    /// <summary>The variables a case clears: git and gh config, tokens, shell start-up files, proxies, ssh, T3.</summary>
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
        // Refused before anything is allocated: a folder PATH cannot carry, or one the T3 policy retains.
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

    /// <summary>The one PATH folder: the fake gh, the fake ssh and the git that skips system config.</summary>
    public string Bin => Path.Combine(Scratch, "bin");

    /// <summary>A link to the machine's git, outside PATH: only the <c>git</c> in <see cref="Bin"/> runs it.</summary>
    public string RealGit => Path.Combine(Scratch, "real-git", "git");

    /// <summary>The bare repositories the fake ssh serves, at <c>&lt;host&gt;/&lt;owner&gt;/&lt;repo&gt;.git</c>.</summary>
    public string Remotes => Path.Combine(Scratch, "remotes");

    public string FakeSsh => Path.Combine(Bin, "fake-ssh");

    /// <summary>Each call the fake ssh served, one line per call: the command git asked the far side to run.</summary>
    public string SshLog => Path.Combine(Bin, "ssh.log");

    /// <summary>
    /// A rival push, once: when the next push reaches a served repository, the fake ssh first sets
    /// <c>&lt;ref&gt; &lt;commit&gt;</c> from this file there, as another user's push landing between a
    /// client's last read and its own push would.
    /// </summary>
    public string RivalPush => Path.Combine(Bin, "rival");

    public FakeGitHub GitHub { get; } = null!;

    /// <summary>Each variable the case sets, or clears where the value is null.</summary>
    public IReadOnlyDictionary<string, string?> Variables { get; } = new Dictionary<string, string?>();

    private string GitHubState => Path.Combine(Scratch, "gh");

    private string NoHooks => Path.Combine(Scratch, "no-hooks");

    /// <summary>The first file named <paramref name="name"/> in a PATH value's folders, or null.</summary>
    public static string? FindOnPath(string name, string? path) =>
        (path ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(folder => Path.Combine(folder, name))
            .FirstOrDefault(File.Exists);

    public void Dispose() => _homes.Dispose();

    // A host made inside a case finds that case's git on PATH, a wrapper beside its real-git link;
    // linking to the wrapper would make the new wrapper run itself. Take the machine's git it wraps.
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

    // git writes the value's quoting itself; no path is ever interpolated into config text. This runs
    // before the case's PATH is set, so it finds the machine's git as the link does.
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

    // Every git a case starts finds this one on PATH: the case's own, and dydo's, which strips GIT_*
    // before it starts git, so only a variable set here reaches git and its children. The system
    // config and attributes are skipped, so no machine-wide url.*.insteadOf or pushInsteadOf can send
    // a fetch or push outside the case; HOME's scratch config and the checkout's own remain.
    private const string GitScript = """
        #!/bin/sh
        GIT_CONFIG_NOSYSTEM=1 GIT_ATTR_NOSYSTEM=1 exec "${0%/*}/../real-git/git" "$@"
        """;

    // git runs: <ssh> git@github.com "git-upload-pack 'owner/repo.git'". The fake serves that path from
    // the host's own folder under Remotes, as a real host serves only its own repositories; it logs
    // the request, and refuses any other service or form; nothing leaves the machine. A rival push
    // (RivalPush) lands before the receiving side starts, so the client sees it as the server would.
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
