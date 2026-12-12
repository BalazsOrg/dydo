namespace DynaDocs.Services.Hooks.Plugins;

using System.Text;

/// <summary>
/// The console as a C# plugin meets it (DR 075 §7): no input, and output that reaches nobody. Once a plugin runs, the
/// guard's own output writers are gated: a write from a plugin's flow, its own or from work it starts, is dropped, and
/// every other write passes unchanged. The gates stay for the rest of the call, so a plugin still running past its
/// budget writes nothing into a later hook's notice or the answer.
/// </summary>
internal static class PluginConsole
{
    private static readonly AsyncLocal<bool> InPlugin = new();
    private static readonly Lock Gating = new();
    private static TextWriter? _out;
    private static TextWriter? _error;

    /// <summary>Runs <paramref name="plugin"/> as a plugin's flow. Call it on the plugin's own worker, never the guard's.</summary>
    public static T AsPlugin<T>(Func<T> plugin)
    {
        InPlugin.Value = true;
        return plugin();
    }

    /// <summary>Console.Out and Console.Error gated, each once; what to put back after a plugin ran.</summary>
    public static (TextWriter Out, TextWriter Error) Gate()
    {
        lock (Gating)
        {
            if (!ReferenceEquals(Console.Out, _out))
            {
                Console.SetOut(new GatedWriter(Console.Out));
                _out = Console.Out;
            }

            if (!ReferenceEquals(Console.Error, _error))
            {
                Console.SetError(new GatedWriter(Console.Error));
                _error = Console.Error;
            }

            return (_out, _error);
        }
    }

    /// <summary><paramref name="writer"/>, gated once a plugin has run in this process, as it is otherwise.</summary>
    public static TextWriter Guard(TextWriter writer)
    {
        lock (Gating)
            return _error == null ? writer : new GatedWriter(writer);
    }

    private sealed class GatedWriter : TextWriter
    {
        private readonly TextWriter _inner;

        public GatedWriter(TextWriter inner)
            : base(inner.FormatProvider)
        {
            _inner = inner;
            NewLine = inner.NewLine;
        }

        public override Encoding Encoding => _inner.Encoding;

        public override void Write(char value)
        {
            if (!InPlugin.Value)
                _inner.Write(value);
        }

        public override void Write(char[] buffer, int index, int count)
        {
            if (!InPlugin.Value)
                _inner.Write(buffer, index, count);
        }

        public override void Write(string? value)
        {
            if (!InPlugin.Value)
                _inner.Write(value);
        }

        public override void WriteLine(string? value)
        {
            if (!InPlugin.Value)
                _inner.WriteLine(value);
        }

        public override void Flush() => _inner.Flush();
    }
}
