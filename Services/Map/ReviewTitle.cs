namespace DynaDocs.Services.Map;

using System.Globalization;
using System.Text.RegularExpressions;

internal sealed partial class ReviewTitle
{
    private const string Key = @"[A-Z][A-Z0-9]*-[0-9]+\b";

    private readonly string _team;
    private readonly List<(long First, long Last)> _named = [];

    public ReviewTitle(string identifier, string title)
    {
        _team = Team(identifier);
        foreach (var match in Tickets().Matches(NamedPart(title)).Where(match => match.Groups["team"].Value == _team))
        {
            var first = Number(match.Groups["first"]);
            var last = match.Groups["last"] is { Success: true } end ? Number(end) : first;
            _named.Add((first, first));
            _named.Add((Math.Min(first, last), last));
            _named.AddRange(match.Groups["also"].Captures.Select(also => (Number(also), Number(also))));
        }
    }

    public bool NamesAny => _named.Count > 0;

    public bool Names(string identifier) =>
        Team(identifier) == _team
        && long.TryParse(identifier.AsSpan(_team.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
        && _named.Any(range => range.First <= number && number <= range.Last);

    private static string Team(string identifier) => identifier[..(identifier.LastIndexOf('-') + 1)];

    private static string NamedPart(string title)
    {
        var opening = Opening().Match(title);
        if (!opening.Success)
            return "";
        var named = Aside().Replace(title[opening.Length..], " ");
        return Explanation().Match(named) is { Success: true } explanation ? named[..explanation.Index] : named;
    }

    private static long Number(Capture digits) => long.Parse(digits.Value, NumberStyles.None, CultureInfo.InvariantCulture);

    [GeneratedRegex($@"^\s*(?i:review)\b\s*(?:(?:r|(?i:round)\s+)\d+\s*)?(?:[:·–—-]|(?:of|for)\b)?\s*(?={Key})")]
    private static partial Regex Opening();

    [GeneratedRegex(@"\([^()]*\)")]
    private static partial Regex Aside();

    [GeneratedRegex($@"[:;·(]|\s[–—-]\s+(?!{Key})"
        + @"|\b(?:after|since|before|until|against|without|except|excluding|not|instead|despite|because|following|replacing|superseding|reverting|which|that|while|when|if)\b"
        + $@"|\b(?:of|for|from|on|onto|in|into|over|under|by|via|per|than|vs|versus|(?<!\bwell\s)as|(?<![0-9]\s)to)\s+(?:(?:the|its|their|an?)\s+)?{Key}")]
    private static partial Regex Explanation();

    [GeneratedRegex(@"(?<![\w-])(?<team>[A-Z][A-Z0-9]*-)(?<first>[0-9]{1,18})\b"
        + @"(?:\s*(?:[–—-]|through\b|to\b)\s*\k<team>(?<last>[0-9]{1,18})\b|–(?<last>[0-9]{1,18})\b)?"
        + @"(?:(?:,\s+(?:and\s+)?|\s+and\s+|\s+&\s+)(?<also>[0-9]{1,18})(?![\w-]|\.[0-9]|\s+(?!(?:and|with|plus|at|round|part)\b)\w))*")]
    private static partial Regex Tickets();
}
