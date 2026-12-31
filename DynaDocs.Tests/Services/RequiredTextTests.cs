namespace DynaDocs.Tests.Services;

using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using DynaDocs.Services;
using Dytest.TestTags;

public sealed class RequiredTextTests
{
    private const string Claims =
        "trap: DYD-2091 a rule skipped for lacking text its pattern does not need would stop refusing, with no other sign";

    public sealed record Claim(string Name, string Pattern, RegexOptions Options, string[][]? Required)
    {
        public override string ToString() => Name;
    }

    private static IEnumerable<Claim> AllClaims() =>
    [
        .. BashCommandAnalyzer.DangerousRules.Where(rule => rule.Pattern != null).Select(rule =>
            new Claim(rule.Reason, rule.Pattern!().ToString(), rule.Pattern().Options, rule.Required is [] ? null : rule.Required)),
        .. ConfigFactory.DefaultNudges.Where(nudge => nudge.IsCommandMatch).Select(nudge =>
            new Claim(nudge.Pattern, nudge.Pattern, RegexOptions.IgnoreCase, nudge.Required)),
    ];

    [Fact]
    [Feature("dydo.guard"), UnitTest(needs: "every matching input for every rule", notBuilt: "the hook cannot enumerate the input space"), Trap("a rule skipped for lacking text its pattern does not need would silently stop refusing")]
    [Trait("Job", Claims)]
    public void EveryPattern_NeedsTheTextItIsSaidToNeed_OrIsMarkedAsAlwaysRun()
    {
        var wrong = AllClaims().SelectMany(claim => claim.Required == null
            ? [$"{claim.Name}: nothing says what it needs; name it, or mark the pattern as always run (Always, or an empty Required)"]
            : claim.Required.Where(texts => !Needs(claim, texts))
                .Select(texts => $"{claim.Name}: can match a command without {string.Join(" or ", texts)}")).ToList();

        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    [Fact]
    [Feature("dydo.guard"), UnitTest(needs: "every matching input for every rule", notBuilt: "the hook cannot enumerate the input space"), Trap("a rule skipped for lacking text its pattern does not need would silently stop refusing")]
    [Trait("Job", Claims)]
    public void AWrongClaim_IsRefusedForEveryPattern()
    {
        var missed = AllClaims().SelectMany(claim => (claim.Required ?? [])
            .Where(texts => Needs(claim, [.. texts.Select(text => text + "\u0001")]))
            .Select(texts => $"{claim.Name}: {string.Join(" or ", texts)}")).ToList();

        Assert.True(missed.Count == 0, "the proof accepts a wrong text for:\n" + string.Join("\n", missed));
    }

    [Theory]
    [Feature("dydo.guard"), UnitTest(needs: "every matching input for every rule", notBuilt: "the hook cannot enumerate the input space"), Trap("the proof accepted a nudge that casing outside ASCII lets match without its text")]
    [Trait("Job", "trap: DYD-4893 the proof accepted a nudge that casing outside ASCII lets match without its text")]
    [InlineData("book|\u0130tem", "book")]
    [InlineData("book", "boo\u212A")]
    public void AClaimThatOnlyCasingOutsideAsciiHides_IsRefused(string pattern, string text) =>
        Assert.False(Needs(new Claim(pattern, pattern, RegexOptions.IgnoreCase, [[text]]), [text]), $"the proof accepts {text} for {pattern}");

    private static readonly CultureInfo[] Casings = [CultureInfo.InvariantCulture, new("en-US"), new("tr-TR")];

    private static bool Needs(Claim claim, string[] texts) =>
        texts.All(text => Ascii.IsValid(text))
        && (claim.Options.HasFlag(RegexOptions.CultureInvariant) ? [CultureInfo.InvariantCulture] : Casings).All(culture =>
            new Search([.. texts.Select(text => text.ToLowerInvariant())])
                .After(Get(Parse(claim.Pattern, claim.Options, culture), "Root")!, [""]).Count == 0);

    private static readonly Assembly Regexes = typeof(Regex).Assembly;

    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly Func<string, RegexOptions, CultureInfo, object> Parse = Regexes.GetType("System.Text.RegularExpressions.RegexParser", true)!
        .GetMethod("Parse", Any, [typeof(string), typeof(RegexOptions), typeof(CultureInfo)])!
        .CreateDelegate<Func<string, RegexOptions, CultureInfo, object>>();

    private static readonly MethodInfo CharInClass = Regexes.GetType("System.Text.RegularExpressions.RegexCharClass", true)!
        .GetMethod("CharInClass", Any, [typeof(char), typeof(string)])!;

    private static object? Get(object owner, string member) =>
        owner.GetType().GetProperty(member, Any) is { } property ? property.GetValue(owner) : owner.GetType().GetField(member, Any)!.GetValue(owner);

    private sealed class Search(string[] texts)
    {
        public HashSet<string> After(object node, HashSet<string> states)
        {
            var kind = Get(node, "Kind")!.ToString()!.Replace("atomic", "", StringComparison.Ordinal);
            var children = Enumerable.Range(0, (int)node.GetType().GetMethod("ChildCount", Any)!.Invoke(node, null)!)
                .Select(i => node.GetType().GetMethod("Child", Any)!.Invoke(node, [i])!).ToList();
            return kind switch
            {
                "One" or "Notone" or "Set" => Read(node, kind, states),
                "Multi" => ((string)Get(node, "Str")!).Aggregate(states, (at, c) => Read(at, next => next == c)),
                "Oneloop" or "Onelazy" => Repeat(node, states, at => Read(node, "One", at)),
                "Notoneloop" or "Notonelazy" => Repeat(node, states, at => Read(node, "Notone", at)),
                "Setloop" or "Setlazy" => Repeat(node, states, at => Read(node, "Set", at)),
                "Loop" or "Lazyloop" => Repeat(node, states, at => After(children[0], at)),
                "Concatenate" => children.Aggregate(states, (at, child) => After(child, at)),
                "Alternate" => [.. children.SelectMany(child => After(child, states))],
                "Capture" or "Group" or "Atomic" => After(children[0], states),
                "Nothing" => [],
                "Empty" or "Bol" or "Eol" or "Boundary" or "NonBoundary" or "Beginning" or "Start" or "EndZ" or "End"
                    or "PositiveLookaround" or "NegativeLookaround" or "UpdateBumpalong" => states,
                _ => throw new NotSupportedException($"No text can be proved for a pattern with {kind}; mark it as always run."),
            };
        }

        private HashSet<string> Read(object node, string kind, HashSet<string> states)
        {
            if (kind == "Set")
            {
                var set = Get(node, "Str")!;
                return Read(states, c => (bool)CharInClass.Invoke(null, [c, set])!);
            }
            var one = (char)Get(node, "Ch")!;
            return Read(states, c => c == one == (kind == "One"));
        }

        private HashSet<string> Read(HashSet<string> states, Func<char, bool> takes)
        {
            var next = Enumerable.Range(0, 128).Select(c => (char)c).Where(takes).Select(char.ToLowerInvariant).Distinct().ToList();
            return [.. states.SelectMany(state => next.Select(c => state + c))
                .Where(read => !texts.Any(text => read.EndsWith(text, StringComparison.Ordinal)))
                .Select(read => Enumerable.Range(0, read.Length + 1).Select(from => read[from..])
                    .First(end => texts.Any(text => text.StartsWith(end, StringComparison.Ordinal))))];
        }

        private static HashSet<string> Repeat(object node, HashSet<string> states, Func<HashSet<string>, HashSet<string>> once)
        {
            var (least, most) = ((int)Get(node, "M")!, (int)Get(node, "N")!);
            for (var i = 0; i < least; i++)
                states = once(states);
            HashSet<string> reached = [.. states];
            var fresh = states;
            for (var i = least; i < most && fresh.Count > 0; i++)
            {
                fresh = [.. once(fresh).Except(reached)];
                reached.UnionWith(fresh);
            }
            return reached;
        }
    }
}
