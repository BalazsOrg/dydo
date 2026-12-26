using System.Text.RegularExpressions;

namespace Dydo.Analyzers;

internal static class ContentBans
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private static readonly Regex Url = new(
        """
        (?: \b[a-z][a-z0-9+.-]*:// | \bmailto: )
        (?: (?<=//) (?:[^\s<>"'\[\]{}/?\#@]*@)? \[[0-9a-f:.]+(?:%[a-z0-9._~-]+)?\] )?
        [^\s<>"'\[\]{}]*
        """,
        Options | RegexOptions.IgnorePatternWhitespace);

    private static readonly Regex PathAfterComma = new(@"\G,(?:\.{1,2}|~)?[/\\]", RegexOptions.CultureInvariant);

    private static readonly Regex UpstreamReference = new(
        @"(?<![\p{L}\p{N}_.~/\\-])[a-z0-9][a-z0-9-]*/[a-z0-9._-]+[#!][0-9]+\b", Options);

    private static readonly Regex SlashWord = new(
        @"(?<![\p{L}\p{N}_.~/\\-])(?:[aA][nN][dD]/[oO][rR]|[iI]/[oO])(?![\p{L}\p{N}_~/\\-]|\.[\p{L}\p{N}_.~/\\-])", RegexOptions.CultureInvariant);

    private static readonly Regex BareFileName = new(
        """
        (?<![/\\])
        (?: \b[\w.-]+\.(?:cs|csproj|sln|slnx|fs|fsx|vb|razor|cshtml|ts|tsx|js|jsx|mjs|cjs|py|sh|ps1|sql|md|mdx|rst|adoc|txt|json
            |ya?ml|xml|html|css|scss|toml|props|targets)\b
          | \b(?:Dockerfile|Containerfile|Makefile|GNUmakefile|Jenkinsfile|Vagrantfile|Gemfile|Rakefile|Procfile|Brewfile|Justfile)\b )
        (?![/\\])
        """,
        RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace);

    private static readonly Regex FileLine = new(@"\b[\w.-]*[a-z][\w.-]*:[0-9]+\b", Options);

    private static readonly Regex Path = new(
        """
        ~/\S
        | [\p{L}_.-]/[\p{L}\p{N}_.-]
        | \p{N}/[\p{L}_.-]
        | (?<=^|[\s\p{Ps}\p{Pe}\p{Pi}\p{Pf}`'"<>])/(?!(?-i:summary|remarks|returns|param|typeparam|value|example|exception|see
            |seealso|c|code|para|list|item|term|description|paramref|typeparamref|inheritdoc|include)>)[\p{L}\p{N}_.-]
        | (?<![\p{L}\p{N}_.])\.{1,2}[\\/]
        | [\p{L}\p{N}_.~-]\\[\p{L}\p{N}_.$%]
        | [\p{L}_)]%[\\/]
        | \$[({][^(){}\s]+[)}]\\
        | (?:[\p{L}\p{N}_-][\p{L}_]|\p{L}\p{N})(?:/(?=[\s\p{P}]|$)|\\(?=[\s*,;:]|$))
        | \\\\[\p{L}\p{N}_.$-]
        | \b[a-z]:[\\/]
        | \b[\w.-]+\.(?-i:cs|csproj|sln|slnx|fs|fsx|vb|razor|cshtml|ts|tsx|js|jsx|mjs|cjs|py|sh|ps1|sql|md|mdx|rst|adoc|txt|json
            |ya?ml|xml|html|css|scss|toml|props|targets)\b
        | \b(?-i:Dockerfile|Containerfile|Makefile|GNUmakefile|Jenkinsfile|Vagrantfile|Gemfile|Rakefile|Procfile|Brewfile|Justfile)\b
        """,
        Options | RegexOptions.IgnorePatternWhitespace);

    private static readonly Regex Hash = new(@"\b(?=[a-f0-9]*[0-9])(?=[a-f0-9]*[a-f])[a-f0-9]{7,40}\b", Options);

    private static readonly Regex TimeWord = new(@"\b(?:new|old|now|currently)\b|\bin\s+a\s+real\s+implementation\b", Options);

    private static readonly Regex WhiteSpace = new(@"\s+", RegexOptions.CultureInvariant);

    internal static Violation? Find(string content, int upstreamStart = 0, int upstreamEnd = 0)
    {
        var pointers = Blank(UpstreamReference, BlankUrls(content));
        var text = ByScalar(pointers);
        var words = ByScalar(Blank(SlashWord, pointers));
        var pathText = upstreamEnd > upstreamStart
            ? words.Substring(0, upstreamStart)
                + Blank(BareFileName, words.Substring(upstreamStart, upstreamEnd - upstreamStart))
                + words.Substring(upstreamEnd)
            : words;
        return First(FileLine, content, text, "file-line", "a file:line reference")
            ?? First(Path, content, pathText, "path", "a path")
            ?? First(Hash, content, text, "hash", "a commit hash")
            ?? First(TimeWord, content, text, "time-word", "a time word");
    }

    private static string Blank(Regex regex, string text) => regex.Replace(text, match => new string(' ', match.Length));

    private static string BlankUrls(string text)
    {
        var characters = text.ToCharArray();
        var match = Url.Match(text);
        while (match.Success)
        {
            var end = match.Index + UrlLength(text, match);
            for (var index = match.Index; index < end; index++)
            {
                characters[index] = ' ';
            }

            match = Url.Match(text, end);
        }

        return new string(characters);
    }

    private static int UrlLength(string text, Match match)
    {
        var depth = 0;
        var open = 0;
        for (var index = match.Index; index < match.Index + match.Length; index++)
        {
            if (text[index] == '(' && depth++ == 0)
            {
                open = index;
            }
            else if ((text[index] == ')' || (text[index] == ',' && PathAfterComma.IsMatch(text, index))) && depth == 0)
            {
                return index - match.Index;
            }
            else if (text[index] == ')')
            {
                depth--;
            }
        }

        return (depth > 0 ? open : match.Index + match.Length) - match.Index;
    }

    private static Violation? First(Regex regex, string content, string text, string reason, string what)
    {
        var match = regex.Match(text);
        return match.Success ? Violation.Content(reason, what, Quote(content, text, match)) : null;
    }

    private static string Quote(string content, string text, Match match)
    {
        var start = match.Index;
        while (start > 0 && !char.IsWhiteSpace(text[start - 1]))
        {
            start--;
        }

        var end = match.Index + match.Length;
        while (end < text.Length && !char.IsWhiteSpace(text[end]))
        {
            end++;
        }

        return WhiteSpace.Replace(content.Substring(start, end - start), " ");
    }

    private static string ByScalar(string text)
    {
        var characters = text.ToCharArray();
        for (var index = 0; index < characters.Length - 1; index++)
        {
            if (char.IsSurrogatePair(characters[index], characters[index + 1]))
            {
                characters[index] = characters[index + 1] = StandIn(text, index);
                index++;
            }
        }

        return new string(characters);
    }

    private static char StandIn(string text, int index)
    {
        if (char.IsLetter(text, index))
        {
            return 'ª';
        }

        return char.IsNumber(text, index) ? '٠' : '�';
    }
}
