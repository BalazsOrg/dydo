namespace DynaDocs.Services.GuardClient;

using System.Globalization;
using System.Net.Sockets;

/// <summary>
/// The guard's client (DR 075 §8). It hands each call to the user's warm daemon, starts the daemon when none answers,
/// and runs the full guard itself through its fallback when the daemon can't answer within its budgets. A fallback's
/// answer carries a notice for the agent and a systemMessage for the user, and is logged for <c>dydo check</c>.
/// <para>
/// One call is evaluated once. It counts as sent once its whole frame is written, for the daemon runs every call it
/// reads. Until then, and after a reply saying the daemon did not run it (a version refusal, or unserved), the client
/// may try another daemon or the fallback. Any other end after the call is sent, a reply it cannot read as one of those
/// included, leaves it uncertain whether the guard ran, so the client runs it no more and refuses it, loudly
/// (<see cref="GuardFallbackCause.Uncertain"/>).
/// </para>
/// <para>
/// The client sends a call only to a daemon whose liveness probe has just answered ready, and stops none
/// (<see cref="GuardDaemonHealth"/>): one stuck on a call retires itself, and the next call starts a new one.
/// </para>
/// Self-contained, so a Native AOT executable can compile this folder alone.
/// </summary>
public sealed class GuardClient(GuardDaemonEndpoint endpoint, Func<GuardDaemonLaunch> startDaemon, GuardFallback fallback, GuardClientBudgets budgets)
{
    /// <summary>
    /// A daemon of another version exits for the client's own, and a call that could not be sent whole reached no daemon:
    /// each is tried once more, at once, on a new daemon.
    /// </summary>
    private static readonly HashSet<GuardFallbackCause> TriedOnceMore = [GuardFallbackCause.VersionRefused, GuardFallbackCause.Lost];

    public async Task<GuardClientResult> AnswerAsync(GuardCall call)
    {
        var (answer, failure) = await AskDaemonAsync(call);
        if (failure == null)
            return new(answer!, null);

        var unlogged = new GuardFallbackLog(endpoint).TryAppend(GuardFallbackEntry.Of(call, failure, DateTimeOffset.UtcNow));
        return failure.Cause == GuardFallbackCause.Uncertain
            ? new(GuardFallbackNotice.RefuseUncertain(call, failure, unlogged), failure)
            : new(await FallBackAsync(call, failure, unlogged), failure);
    }

    private async Task<(GuardAnswer? Answer, GuardFallbackReason? Failure)> AskDaemonAsync(GuardCall call)
    {
        var connector = new GuardDaemonConnector(endpoint, startDaemon, budgets);
        var retried = new HashSet<GuardFallbackCause>();
        while (true)
        {
            var (connection, unsent) = await connector.ConnectAsync();
            if (connection == null)
                return (null, unsent);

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
            var budget = budgets.Reply.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture);
            try
            {
                await GuardDaemonProtocol.WriteCallAsync(connection, call, deadline.Token);
            }
            catch (OperationCanceledException)
            {
                return (null, new(GuardFallbackCause.ReplyTimeout, $"the daemon did not read the whole call within the {budget} s reply budget"));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or SocketException)
            {
                return (null, new(GuardFallbackCause.Lost, $"the connection broke before the call was sent whole: {ex.Message}"));
            }

            try
            {
                return (await GuardDaemonProtocol.ReadReplyAsync(connection, deadline.Token), null);
            }
            catch (OperationCanceledException)
            {
                return (null, new(GuardFallbackCause.Uncertain, $"the daemon was sent the call and gave no reply within the {budget} s reply budget"));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or SocketException)
            {
                return (null, new(GuardFallbackCause.Uncertain, $"the connection broke after the call was sent, before the daemon's reply: {ex.Message}"));
            }
        }
    }

    // Only a reply that says so leaves the call certainly unrun.
    private static GuardFallbackReason Refusal(GuardReply reply) => reply.Status switch
    {
        GuardReplyStatus.VersionMismatch => new(GuardFallbackCause.VersionRefused, reply.Stderr),
        GuardReplyStatus.Unserved => new(GuardFallbackCause.Unserved, reply.Stderr),
        GuardReplyStatus.Uncertain => new(GuardFallbackCause.Uncertain, reply.Stderr),
        _ => new(GuardFallbackCause.Uncertain, $"the daemon replied with status {(byte)reply.Status}, which this client cannot read: {reply.Stderr}"),
    };

    private async Task<GuardAnswer> FallBackAsync(GuardCall call, GuardFallbackReason failure, string? unlogged)
    {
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
