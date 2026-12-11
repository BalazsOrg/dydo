namespace DynaDocs.Services.GuardClient;

using System.Globalization;

/// <summary>
/// One guard call as the client hands it to the daemon: everything <c>dydo guard</c> reads from its
/// process. <see cref="Cwd"/> is empty when the client's working directory no longer exists.
/// <see cref="Stdin"/> is the text the client read from its standard input, empty when it read none
/// (a terminal, or a pipe that stayed open past the guard's wait): the guard reads both as no payload.
/// <see cref="Culture"/> and <see cref="UiCulture"/> are the names of the cultures a fresh dydo would
/// start in, which the client's runtime derives from its locale the same way.
/// </summary>
public sealed record GuardCall(
    string DydoVersion,
    IReadOnlyList<string> Argv,
    string Cwd,
    IReadOnlyList<KeyValuePair<string, string>> Environment,
    string Culture,
    string UiCulture,
    string Stdin)
{
    /// <summary>A call from a client of <paramref name="dydoVersion"/>, carrying this process's working directory, environment and culture.</summary>
    public static GuardCall FromThisProcess(string dydoVersion, IReadOnlyList<string> argv, string stdin)
    {
        string cwd;
        try
        {
            cwd = System.Environment.CurrentDirectory;
        }
        catch (IOException)
        {
            cwd = "";
        }

        var environment = new List<KeyValuePair<string, string>>();
        foreach (System.Collections.DictionaryEntry entry in System.Environment.GetEnvironmentVariables())
            environment.Add(new((string)entry.Key, (string?)entry.Value ?? ""));

        return new GuardCall(dydoVersion, argv, cwd, environment,
            CultureInfo.CurrentCulture.Name, CultureInfo.CurrentUICulture.Name, stdin);
    }
}
