namespace DynaDocs.Services;

/// <summary>
/// What one <c>env</c> does before it runs the words after it, its options read as env reads them (DYD-4338):
/// short ones bundled (<c>-iC DIR</c>) or with their value attached (<c>-CDIR</c>), long ones with <c>=</c>, with
/// the next word, or cut short (<c>--chd DIR</c>). Both GNU's env and uutils' count: only uutils' takes <c>-C=DIR</c>
/// and <c>-f FILE</c>, and GNU's fails on them. <see cref="Next"/> is the word it goes on with,
/// <see cref="Folder"/> the word that names the folder it moves to and where the name starts in it, and
/// <see cref="Script"/> the string <c>-S</c> splits, with the words after it.
/// </summary>
internal readonly record struct EnvCall(int Next, (int Word, int Start)? Folder, string? Script)
{
    private const char Chdir = 'C';
    private const char SplitString = 'S';

    // The options that take a value: these letters, and these names in full or cut short.
    private const string ValueLetters = "CSuaf";

    private static readonly (string Name, char Letter)[] ValueNames =
        [("--chdir", Chdir), ("--split-string", SplitString), ("--unset", 'u'), ("--argv0", 'a'), ("--file", 'f')];

    /// <summary>Reads the env whose own words start at <paramref name="from"/>.</summary>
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

    // The value-taking option a word gives, and where its value starts in the word, or null when that is the next word.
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
