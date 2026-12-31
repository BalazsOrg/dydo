namespace DynaDocs.Tests.Statechart;

using System.Collections;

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
