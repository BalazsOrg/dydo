namespace DynaDocs.Tests.Map;

using System.Text;
using System.Text.RegularExpressions;
using DynaDocs.Commands;

/// <summary>
/// Runs <c>dydo map</c> through the registered command line, in process, the way a user starts it: it
/// waits for the printed URL, lets the case browse it, then stops the command as Ctrl+C does and
/// returns its exit code and output. A run that exits before serving, as without a key, returns at once.
/// </summary>
internal static partial class MapRun
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    public static async Task<(int Code, string Stdout, string Stderr)> Serve(
        Func<MapBrowser, Task> whileServing, params string[] options)
    {
        var watch = new LineWatch();
        var (code, _, stderr) = await ConsoleCapture.AllAsync(async () =>
        {
            Console.SetOut(watch);
            using var stop = new CancellationTokenSource();
            var run = CliParsing.Parse(DydoRootCommand.Create(), ["map", .. options]).InvokeAsync(cancellationToken: stop.Token);
            var served = await Task.WhenAny(watch.Url, run, Task.Delay(Patience));
            if (served == run)
                return await run;
            if (served != watch.Url)
            {
                await stop.CancelAsync();
                await run;
                throw new TimeoutException($"dydo map printed no URL: {watch}");
            }

            using var browser = new MapBrowser(await watch.Url);
            try
            {
                await whileServing(browser);
            }
            finally
            {
                await stop.CancelAsync();
            }

            return await run.WaitAsync(Patience);
        });
        return (code, watch.ToString(), stderr);
    }

    /// <summary>Console output that resolves <see cref="Url"/> once the serving line is printed.</summary>
    private sealed partial class LineWatch : TextWriter
    {
        private readonly StringBuilder _text = new();
        private readonly TaskCompletionSource<Uri> _url = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<Uri> Url => _url.Task;

        public override Encoding Encoding => Encoding.UTF8;

        public override void Write(char value) => Append(value.ToString());

        public override void Write(string? value) => Append(value ?? "");

        public override void Write(char[] buffer, int index, int count) => Append(new string(buffer, index, count));

        public override string ToString()
        {
            lock (_text) return _text.ToString();
        }

        private void Append(string value)
        {
            string text;
            lock (_text) text = _text.Append(value).ToString();
            if (Serving().Match(text) is { Success: true } match)
                _url.TrySetResult(new Uri(match.Groups[1].Value));
        }

        // The reference promises only that the URL is printed, so the URL alone is looked for.
        [GeneratedRegex(@"(http://localhost:[0-9]+/)")]
        private static partial Regex Serving();
    }
}
