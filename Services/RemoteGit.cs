namespace DynaDocs.Services;

/// <summary>
/// The git calls of <c>dydo archive</c> that go to a remote. Git asks nothing at the terminal (<see cref="GitRunner"/>), nor does
/// OpenSSH; an askpass program or credential helper of the user's still can. A question and a fetch end at their limit, and the caller then keeps what it
/// could not check. A push has none: stopped half way, it would leave open what the remote did.
/// </summary>
internal static class RemoteGit
{
    /// <summary>How long a remote has to answer a question.</summary>
    internal static TimeSpan AnswerLimit { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How long a fetch may take. A remote is asked first, so one that is away is found out by <see cref="AnswerLimit"/>.</summary>
    internal static TimeSpan TransferLimit { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary><c>git ls-remote</c> in <paramref name="cwd"/>; <paramref name="isolated"/> drops every inherited <c>GIT_*</c> variable.</summary>
    public static GitResult Ask(string cwd, bool isolated, params string[] args) => Run(cwd, isolated, AnswerLimit, args);

    public static GitResult Fetch(string cwd, bool isolated, params string[] args) => Run(cwd, isolated, TransferLimit, args);

    public static GitResult Push(string cwd, bool isolated, params string[] args) => Run(cwd, isolated, null, args);

    /// <summary>The output of a call that must succeed; otherwise throws with <paramref name="failure"/> and what git said.</summary>
    public static string Require(GitResult result, string failure) =>
        result.Ok ? result.Text.TrimEnd('\r', '\n') : throw new InvalidDataException(WorktreeEntry.OneLine($"{failure}: {result.ErrorLine}"));

    private static GitResult Run(string cwd, bool isolated, TimeSpan? limit, string[] args)
    {
        var environment = new Dictionary<string, string>();
        if (QuietSsh(cwd, isolated, [.. args.TakeWhile(arg => arg.StartsWith("--", StringComparison.Ordinal))]) is { } command)
            environment["GIT_SSH_COMMAND"] = command;
        return GitRunner.RunRemote(cwd, environment, !isolated, limit, args);
    }

    // The ssh command git would run, in git's own order, told not to ask. Null leaves it as it is: only OpenSSH is known to take
    // the option, and a wrapper may take none. The settings are read where the call reads them: "at" is where it says its repository is.
    private static string? QuietSsh(string cwd, bool isolated, string[] at)
    {
        string? Inherited(string name) => !isolated && Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;
        string? Configured(string key)
        {
            string[] get = [.. at, "config", "--get", key];
            var found = isolated ? SafeDeleteGit.Read(cwd, get) : GitRunner.Run(cwd, get);
            return found.Ok && found.Text.Trim() is { Length: > 0 } value ? value : null;
        }

        var command = Inherited("GIT_SSH_COMMAND") ?? Configured("core.sshCommand")
            ?? (Inherited("GIT_SSH") is { } program ? $"'{program.Replace("'", "'\\''", StringComparison.Ordinal)}'" : "ssh");
        var variant = Inherited("GIT_SSH_VARIANT") ?? Configured("ssh.variant") ?? "auto";
        var openSsh = variant == "auto" ? ProgramOf(command) is "ssh" or "ssh.exe" : variant == "ssh";
        return openSsh ? command + " -o BatchMode=yes" : null;
    }

    private static string ProgramOf(string command)
    {
        var quote = command[0] is '"' or '\'' ? command[0] : ' ';
        var first = command.TrimStart(quote).Split(quote)[0];
        return first[(first.LastIndexOfAny(['/', '\\']) + 1)..].ToLowerInvariant();
    }
}
