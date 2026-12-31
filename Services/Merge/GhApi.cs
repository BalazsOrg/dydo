namespace DynaDocs.Services.Merge;

using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DynaDocs.Utils;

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

    // QUIRK(gh): it also exits 1 for GraphQL errors, which come in a whole answer.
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
        }
    }

    [GeneratedRegex(@"\AHTTP/\S+ (?<code>\d{3})")]
    private static partial Regex StatusLineRegex();

    [GeneratedRegex(@"\r?\n\r?\n")]
    private static partial Regex HeaderEndRegex();
}
