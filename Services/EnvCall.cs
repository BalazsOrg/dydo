namespace DynaDocs.Services;

internal readonly record struct EnvCall(int Next, (int Word, int Start)? Folder, string? Script)
{
    private const char Chdir = 'C';
    private const char SplitString = 'S';

    private const string ValueLetters = "CSuaf";

    private static readonly (string Name, char Letter)[] ValueNames =
        [("--chdir", Chdir), ("--split-string", SplitString), ("--unset", 'u'), ("--argv0", 'a'), ("--file", 'f')];

    public static EnvCall Read(IReadOnlyList<string> words, int from)
    {
        (int Word, int Start)? folder = null;
        var at = from;
        for (; at < words.Count && (words[at].StartsWith('-') || words[at] == PlainExpansion.SubstitutedWord); at++)
        {
            if (words[at] is "-" or "--")
                return new EnvCall(at + 1, folder, null);
            if (ValueOption(words[at]) is not { } option)
                continue;
            var value = option.Start is { } start ? (Word: at, Start: start) : (Word: ++at, Start: 0);
            if (at >= words.Count)
                break;
            if (option.Letter == SplitString)
                return new EnvCall(words.Count, folder, string.Join(' ', words.Skip(at + 1).Prepend(words[at][value.Start..])));
            if (option.Letter == Chdir)
                folder = value;
        }
        return new EnvCall(at, folder, null);
    }

    private static (char Letter, int? Start)? ValueOption(string word)
    {
        if (word.StartsWith("--", StringComparison.Ordinal))
            return LongOption(word);
        var at = word.AsSpan().IndexOfAny(ValueLetters);
        if (at < 0)
            return null;
        var start = at + 1;
        if (start == word.Length)
            return (word[at], null);
        return (word[at], word[start] == '=' ? start + 1 : start);
    }

    private static (char Letter, int? Start)? LongOption(string word)
    {
        var equals = word.IndexOf('=');
        var name = equals < 0 ? word : word[..equals];
        var letter = ValueNames.FirstOrDefault(option => option.Name.StartsWith(name, StringComparison.Ordinal)).Letter;
        if (letter == default)
            return null;
        return (letter, equals < 0 ? null : equals + 1);
    }
}
