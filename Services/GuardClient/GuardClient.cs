namespace DynaDocs.Services.GuardClient;

using System.Globalization;
using System.Net.Sockets;

/// <summary>
/// The guard's client (DR 075 §8). It hands each call to the user's warm daemon, starts the daemon when none answers,
/// and runs the full guard itself through its fallback when the daemon can't answer within its budgets. A fallback's
/// answer carries a notice for the agent and a systemMessage for the user, and is logged for <c>dydo check</c>.
/// Self-contained, so a Native AOT executable can compile this folder alone.
/// </summary>
public sealed class GuardClient(GuardDaemonEndpoint endpoint, Func<GuardDaemonLaunch> startDaemon, GuardFallback fallback, GuardClientBudgets budgets)
{
    /// <summary>
    /// A daemon of another version exits for the client's own, and a connection lost before its reply most often met a
    /// daemon on its way out: each failure is tried once more, at once, on a new daemon.
    /// </summary>
    private static readonly HashSet<GuardFallbackCause> TriedOnceMore = [GuardFallbackCause.VersionRefused, GuardFallbackCause.Lost];

    public async Task<GuardClientResult> AnswerAsync(GuardCall call)
    {
        var (answer, failure) = await AskDaemonAsync(call);
        return failure == null ? new(answer!, null) : new(await FallBackAsync(call, failure), failure);
    }

    private async Task<(GuardAnswer? Answer, GuardFallbackReason? Failure)> AskDaemonAsync(GuardCall call)
    {
        var connector = new GuardDaemonConnector(endpoint, startDaemon, budgets.Startup);
        var retried = new HashSet<GuardFallbackCause>();
        while (true)
        {
            var (connection, unreachable) = await connector.ConnectAsync();
            if (connection == null)
                return (null, unreachable);

            var (reply, failure) = await ExchangeAsync(connection, call);
            if (reply is { Status: GuardReplyStatus.Answered })
                return (new GuardAnswer(reply.ExitCode, reply.Stdout, reply.Stderr), null);

            failure ??= Refusal(reply!);
            if (!TriedOnceMore.Contains(failure.Cause) || !retried.Add(failure.Cause))
                return (null, failure);
        }
    }

    private async Task<(GuardReply? Reply, GuardFallbackReason? Failure)> ExchangeAsync(Stream connection, GuardCall call)
    {
        await using (connection)
        {
            using var deadline = new CancellationTokenSource(budgets.Reply);
            try
            {
                await GuardDaemonProtocol.WriteCallAsync(connection, call, deadline.Token);
                return (await GuardDaemonProtocol.ReadReplyAsync(connection, deadline.Token), null);
            }
            catch (OperationCanceledException)
            {
                var budget = budgets.Reply.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture);
                return (null, new(GuardFallbackCause.ReplyTimeout, $"the daemon gave no reply within the {budget} s reply budget"));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or SocketException)
            {
                return (null, new(GuardFallbackCause.Lost, $"the connection broke before the daemon's reply: {ex.Message}"));
            }
        }
    }

    private static GuardFallbackReason Refusal(GuardReply reply) =>
        new(reply.Status == GuardReplyStatus.VersionMismatch ? GuardFallbackCause.VersionRefused : GuardFallbackCause.Unserved, reply.Stderr);

    private async Task<GuardAnswer> FallBackAsync(GuardCall call, GuardFallbackReason failure)
    {
        var unlogged = new GuardFallbackLog(endpoint).TryAppend(GuardFallbackEntry.Of(call, failure, DateTimeOffset.UtcNow));
        GuardAnswer answer;
        try
        {
            answer = await fallback(call);
        }
        catch (Exception ex)
        {
            return GuardFallbackNotice.Refuse(call, failure, ex.Message, unlogged);
        }

        return GuardFallbackNotice.Apply(answer, call, failure, unlogged);
    }
}
