namespace DynaDocs.Tests.Map;

using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>
/// A fake Linear GraphQL endpoint on loopback HTTP. dydo reaches it through <c>DYDO_LINEAR_ENDPOINT</c>,
/// as it would reach Linear, so no case ever calls the real API. It records every call and answers
/// from <see cref="Answer"/>; requests are served concurrently, and <see cref="MostAtOnce"/> counts
/// how many were in flight together. A query that does not select what Linear would need to send the
/// fake's answer, or does not bind its cursors and ids, is refused (<see cref="LinearQueries"/>).
/// </summary>
internal sealed partial class FakeLinear : IDisposable
{
    public const string Key = "lin_api_fake_key_for_tests";

    private readonly LoopbackServer _server;
    private readonly List<LinearCall> _calls = [];
    private int _inFlight;
    private int _mostAtOnce;

    public FakeLinear()
    {
        _server = new LoopbackServer(RespondAsync);
        Endpoint = new Uri($"http://127.0.0.1:{_server.Port}/graphql");
    }

    public Uri Endpoint { get; }

    public IReadOnlyList<LinearCall> Calls
    {
        get { lock (_calls) return [.. _calls]; }
    }

    public int MostAtOnce => Volatile.Read(ref _mostAtOnce);

    public Func<LinearCall, Task<(int Status, string Body)>> Answer { get; set; } =
        call => throw new InvalidOperationException($"the fake has no answer for {call.Operation}");

    /// <summary>
    /// By default there are no older Reviews, no closed tickets inside or before the ones asked about, and every requested
    /// ticket has empty history.
    /// </summary>
    public Func<LinearCall, string> Lookup { get; set; } = call => call.Operation == "LastChanges"
        ? LinearJson.LinkedPage([.. TicketId().Matches(call.Query).Select(id => $"\"id\":{id.Value},\"history\":{{\"nodes\":[]}}")])
        : LinearJson.LinkedPage();

    [GeneratedRegex("\"id-[0-9]+\"")]
    private static partial Regex TicketId();

    /// <summary>Answers each call with HTTP 200 and the body for it.</summary>
    public void Serve(Func<LinearCall, string> body) => Answer = call => Task.FromResult((200, body(call)));

    /// <summary>Answers every call with the same status and body.</summary>
    public void Fail(int status, string body) => Answer = _ => Task.FromResult((status, body));

    public int CallsTo(string operation) => Calls.Count(call => call.Operation == operation);

    private async Task RespondAsync(HttpListenerContext context)
    {
        var now = Interlocked.Increment(ref _inFlight);
        int seen;
        while (now > (seen = Volatile.Read(ref _mostAtOnce)) && Interlocked.CompareExchange(ref _mostAtOnce, now, seen) != seen)
        {
        }

        try
        {
            using var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8);
            var call = Parse(await reader.ReadToEndAsync(), context.Request);
            lock (_calls) _calls.Add(call);

            int status;
            string body;
            try
            {
                (status, body) = LinearQueries.Refusal(call) is { } refusal
                    ? (200, Error("fake Linear refused the query: " + refusal))
                    : await Answered(call);
            }
            catch (InvalidOperationException ex)
            {
                (status, body) = (200, Error(ex.Message));
            }

            var bytes = Encoding.UTF8.GetBytes(body);
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/json";
            context.Response.ContentLength64 = bytes.Length;
            await context.Response.OutputStream.WriteAsync(bytes);
            context.Response.Close();
        }
        catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
        {
            // The client went away; nothing to answer.
        }
        finally
        {
            Interlocked.Decrement(ref _inFlight);
        }
    }

    private static string Error(string message) => $$"""{"errors":[{"message":{{JsonSerializer.Serialize(message)}}}]}""";

    private Task<(int Status, string Body)> Answered(LinearCall call) =>
        call.Operation is "MapReviewsOf" or "LastChanges" or "ClosedInside" or "MapClosedBlockers" ? Task.FromResult((200, Lookup(call))) : Answer(call);

    private static LinearCall Parse(string text, HttpListenerRequest request)
    {
        using var body = JsonDocument.Parse(text);
        var query = body.RootElement.GetProperty("query").GetString()!;
        var variables = body.RootElement.TryGetProperty("variables", out var vars) && vars.ValueKind == JsonValueKind.Object
            ? vars.EnumerateObject().ToDictionary(variable => variable.Name, variable => variable.Value.GetString())
            : [];
        return new LinearCall(
            OperationName().Match(query).Groups[1].Value, query, variables,
            request.Headers["Authorization"], request.HttpMethod, request.ContentType);
    }

    public void Dispose() => _server.Dispose();

    [GeneratedRegex(@"^\s*query (\w+)")]
    private static partial Regex OperationName();
}
