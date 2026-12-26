namespace DynaDocs.Tests.Statechart;

using System.Collections;

/// <summary>
/// This process's environment while a row runs dydo's own code in it, and so of every process that code starts:
/// <see cref="StatechartSandbox.Variables"/> without the proxies. .NET keeps the first proxy it reads for the whole
/// process, and the next row's server is another. What .NET read before the row keeps the machine's value, such as the
/// file-locking switch DOTNET_SYSTEM_IO_DISABLEFILELOCKING (open: DYD-3536, DYD-3575).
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
