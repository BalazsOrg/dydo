namespace DynaDocs.Tests.Statechart;

using System.Collections;

/// <summary>
/// This process's environment while a row runs dydo's own code in it: the sandbox's variables and nothing of the
/// machine's, so every path that code reads from a variable, and every process it starts, stays in the row. The proxies
/// are left out: .NET keeps the first proxy it reads for the whole process, and the next row's server is another.
/// Disposing it puts the machine's environment back. Rows that use it run alone (<see cref="StatechartProcessCollection"/>).
/// </summary>
internal sealed class StatechartProcessEnvironment : IDisposable
{
    private readonly Dictionary<string, string> _saved = Current();

    public StatechartProcessEnvironment(StatechartSandbox sandbox) =>
        Replace(sandbox.Variables().Where(pair => !StatechartSandbox.Proxies.Contains(pair.Key)).ToDictionary());

    public void Dispose() => Replace(_saved);

    private static void Replace(Dictionary<string, string> variables)
    {
        foreach (var name in Current().Keys) Environment.SetEnvironmentVariable(name, null);
        foreach (var (name, value) in variables) Environment.SetEnvironmentVariable(name, value);
    }

    private static Dictionary<string, string> Current() =>
        Environment.GetEnvironmentVariables().Cast<DictionaryEntry>().ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!);
}
