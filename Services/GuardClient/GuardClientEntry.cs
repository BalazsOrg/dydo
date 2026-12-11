namespace DynaDocs.Services.GuardClient;

/// <summary>
/// The client as a process runs it, whichever executable hosts it: it reads the call's stdin through Console.In as
/// the guard reads it, answers the call through <see cref="GuardClient"/>, writes the answer through Console.Out and
/// Console.Error, and returns its exit code for the process to exit with.
/// </summary>
public static class GuardClientEntry
{
    private static readonly TimeSpan GuardsStdinWait = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan GuardsPostWriteStdinWait = TimeSpan.FromSeconds(4);

    /// <param name="argv">The argv after <c>guard</c>.</param>
    public static async Task<int> RunAsync(GuardClient client, string dydoVersion, IReadOnlyList<string> argv)
    {
        var stdin = await ReadStdinAsync(argv.Contains("--post-write") ? GuardsPostWriteStdinWait : GuardsStdinWait);
        var answer = (await client.AnswerAsync(GuardCall.FromThisProcess(dydoVersion, argv, stdin))).Answer;
        await Console.Out.WriteAsync(answer.Stdout);
        await Console.Out.FlushAsync();
        await Console.Error.WriteAsync(answer.Stderr);
        await Console.Error.FlushAsync();
        return answer.ExitCode;
    }

    private static async Task<string> ReadStdinAsync(TimeSpan wait)
    {
        if (!Console.IsInputRedirected)
            return "";
        var stdin = Console.In;
        var reading = Task.Run(stdin.ReadToEnd);
        return await Task.WhenAny(reading, Task.Delay(wait)) == reading ? await reading : "";
    }
}
