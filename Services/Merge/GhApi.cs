namespace DynaDocs.Services.Merge;

using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DynaDocs.Utils;

/// <summary>
/// GitHub's REST API through the installed gh CLI on one host. gh runs without a shell, with an explicit
/// <c>--hostname</c> and without <c>GH_REPO</c> or <c>GH_HOST</c>, so it reads and writes only the
/// path the caller names. A body goes on standard input, never on the command line.
/// </summary>
internal sealed partial class GhApi(string host, string executable = "gh") : IGitHubApi
{
    private static readonly UTF8Encoding Utf8 = new(false);

    public GitHubReply Send(string method, string path, JsonObject? body = null)
    {
        try
        {
            using var process = Process.Start(StartInfo(InstalledProgram.Require(executable), host, method, path, body != null))!;
            var error = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEndAsync();
            WriteInput(process, body);
            process.WaitForExit();
            return Parse(output.Result, error.Result.Trim(), process.ExitCode, path == "graphql");
        }
        catch (Win32Exception ex)
        {
            return new GitHubReply(0, null, $"gh could not start: {ex.Message}");
        }
    }

    internal static ProcessStartInfo StartInfo(string executable, string host, string method, string path, bool hasBody)
    {
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8,
            StandardInputEncoding = Utf8,
            CreateNoWindow = true
        };
        start.Environment.Remove("GH_REPO");
        start.Environment.Remove("GH_HOST");
        foreach (var argument in (string[])["api", path, "--hostname", host, "--method", method, "--include"])
            start.ArgumentList.Add(argument);
        if (hasBody)
        {
            start.ArgumentList.Add("--input");
            start.ArgumentList.Add("-");
        }
        return start;
    }

    /// <summary>
    /// gh's <c>--include</c> output: the status line and headers, a blank line, then the body. Output
    /// without a status line means gh never had an answer from GitHub. gh prints that line before it reads the
    /// body, so a good status alone is no answer either: what was cut off may be what forbids the merge.
    /// </summary>
    internal static GitHubReply Parse(string output, string error, int exitCode, bool graphQl)
    {
        var status = StatusLineRegex().Match(output);
        if (!status.Success)
            return new GitHubReply(0, null, error.Length > 0 ? error : "gh printed no HTTP answer");

        var body = HeaderEndRegex().Split(output, 2) is [_, var rest] ? rest.Trim() : "";
        var code = int.Parse(status.Groups["code"].Value);
        var json = Json(body);
        return code is >= 200 and < 300 && Broken(code, json, exitCode, error, graphQl) is { } why
            ? new GitHubReply(0, null, $"GitHub answered HTTP {code}, but {why}")
            : new GitHubReply(code, json, error);
    }

    // gh also exits 1 for GraphQL errors, which come in a whole answer. Only a 204 has no body.
    private static string? Broken(int code, JsonNode? json, int exitCode, string error, bool graphQl)
    {
        if (exitCode != 0 && !(graphQl && exitCode == 1 && GitHubJson.Items(json, "errors").Any()))
            return $"gh ended with an error: {(error.Length > 0 ? error : $"exit {exitCode}")}";
        return json == null && code != 204 ? "its body is not whole JSON" : null;
    }

    private static JsonNode? Json(string body)
    {
        if (body.Length == 0)
            return null;
        try
        {
            return JsonNode.Parse(body);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // A gh that fails before it reads its input (no login, say) closes the pipe; its output says why.
    private static void WriteInput(Process process, JsonObject? body)
    {
        try
        {
            if (body != null)
                process.StandardInput.Write(body.ToJsonString());
            process.StandardInput.Close();
        }
        catch (IOException)
        {
            // The error is read from the process's own output.
        }
    }

    [GeneratedRegex(@"\AHTTP/\S+ (?<code>\d{3})")]
    private static partial Regex StatusLineRegex();

    [GeneratedRegex(@"\r?\n\r?\n")]
    private static partial Regex HeaderEndRegex();
}
