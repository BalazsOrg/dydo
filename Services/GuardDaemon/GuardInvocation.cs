namespace DynaDocs.Services.GuardDaemon;

using System.Collections;
using System.Globalization;
using DynaDocs.Services.GuardClient;

/// <summary>
/// Runs one call inside the daemon as a fresh <c>dydo guard</c> process would run it: the process
/// takes the call's working directory, environment, culture, stdin, stdout and stderr for the run,
/// and gets its own back afterwards, whatever the guard does. Calls must not overlap: all of it is
/// process-wide.
/// <para>
/// A call the process could not take on never reached the guard, so its reply is unserved and the client
/// runs the guard itself. Once the guard entry has been called, a failure, its own or the process's
/// restore after it, leaves it unknown what the guard did: it is thrown, for the caller to answer the call
/// as uncertain.
/// </para>
/// </summary>
public static class GuardInvocation
{
    /// <param name="entry">The guard's entry, given the argv after <c>guard</c>.</param>
    public static async Task<GuardReply> RunAsync(GuardCall call, Func<string[], Task<int>> entry)
    {
        var saved = SavedProcess.Capture();
        try
        {
            try
            {
                EnterEnvironment(call.Environment);
                // TimeZoneInfo.Local is cached for the process and read from TZ when first used.
                TimeZoneInfo.ClearCachedData();
                EnterDirectory(call.Cwd);
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(call.Culture);
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(call.UiCulture);
            }
            catch (Exception ex)
            {
                // The client runs the guard itself, which then fails as a fresh process does.
                return GuardReply.Unserved($"dydo guard daemon could not run the call: {ex.GetType().Name}: {ex.Message}");
            }

            var stdout = new StringWriter();
            var stderr = new StringWriter();
            Console.SetIn(new StringReader(call.Stdin));
            Console.SetOut(stdout);
            Console.SetError(stderr);

            var exitCode = await entry([.. call.Argv]);
            return new GuardReply(GuardReplyStatus.Answered, exitCode, stdout.ToString(), stderr.ToString());
        }
        finally
        {
            saved.Restore();
        }
    }

    private static void EnterEnvironment(IReadOnlyList<KeyValuePair<string, string>> environment)
    {
        var wanted = new Dictionary<string, string>(NameComparer);
        foreach (var (name, value) in environment)
            wanted[name] = value;
        foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
            if (!wanted.ContainsKey((string)entry.Key))
                Environment.SetEnvironmentVariable((string)entry.Key, null);
        foreach (var (name, value) in wanted)
            Environment.SetEnvironmentVariable(name, value);
    }

    // An empty cwd is a client whose working directory was deleted under it (DYD-1898): the call runs
    // in a directory that is gone too, so the guard meets the same missing directory.
    private static void EnterDirectory(string cwd)
    {
        if (cwd.Length > 0)
        {
            Environment.CurrentDirectory = Path.IsPathRooted(cwd)
                ? cwd
                : throw new ArgumentException($"The call's working directory is not absolute: {cwd}");
            return;
        }

        var gone = Directory.CreateTempSubdirectory("dydo-guard-gone-").FullName;
        Environment.CurrentDirectory = gone;
        Directory.Delete(gone);
    }

    private static StringComparer NameComparer =>
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private sealed record SavedProcess(
        string Directory, IDictionary Environment, TextReader In, TextWriter Out, TextWriter Error,
        CultureInfo Culture, CultureInfo UiCulture)
    {
        public static SavedProcess Capture() => new(
            System.Environment.CurrentDirectory, System.Environment.GetEnvironmentVariables(),
            Console.In, Console.Out, Console.Error, CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);

        public void Restore()
        {
            Console.SetIn(In);
            Console.SetOut(Out);
            Console.SetError(Error);
            CultureInfo.CurrentCulture = Culture;
            CultureInfo.CurrentUICulture = UiCulture;
            var environment = new List<KeyValuePair<string, string>>();
            foreach (DictionaryEntry entry in Environment)
                environment.Add(new((string)entry.Key, (string?)entry.Value ?? ""));
            EnterEnvironment(environment);
            // Last: the one step that can fail, when the daemon's own directory has been removed.
            System.Environment.CurrentDirectory = Directory;
        }
    }
}
