namespace DynaDocs.Services.Hooks;

using System.Text.RegularExpressions;

/// <summary>
/// What a hook handles: its events, the one host it may name, the tools its <see cref="Matcher"/> names,
/// and the budget a process hook runs under (DR 075 §6, §7).
/// </summary>
public sealed record HookDeclaration(IReadOnlySet<HookEvent> Events, HookHost? Host, Regex? Matcher, TimeSpan Budget)
{
    public static readonly TimeSpan DefaultBudget = TimeSpan.FromSeconds(2);

    private static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(250);

    /// <summary>Every call, on both hosts: a hook whose declaration cannot be read speaks on each one.</summary>
    public static HookDeclaration Everything { get; } =
        new(new HashSet<HookEvent>(Enum.GetValues<HookEvent>()), null, null, DefaultBudget);

    /// <summary>A matcher, as the hosts' own hook matchers read: the whole tool name, in any case.</summary>
    public static Regex ToolMatcher(string pattern) =>
        new($"^(?:{pattern})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, MatchTimeout);

    public bool Handles(HookPayload payload) =>
        Events.Contains(payload.Event)
        && (Host == null || Host == payload.Host)
        && (Matcher == null || (payload.Tool != null && Matcher.IsMatch(payload.Tool)));
}
