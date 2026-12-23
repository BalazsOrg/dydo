namespace DynaDocs.Tests.Map;

using System.Text.RegularExpressions;

/// <summary>
/// The selections and variable bindings a GraphQL query asks for, parsed from its text, so the fake can
/// refuse a query that would not get from Linear the fields the fake answers with. A required shape is
/// written as a query; the actual query covers it when every required field, at the same path, is
/// selected with every argument the shape names, fragments expanded and comments ignored, and every
/// required variable is declared with the same type. An argument the shape leaves out, such as a
/// transport page size, is not compared.
/// </summary>
internal static partial class GraphQLShape
{
    /// <summary>What <paramref name="query"/> lacks of <paramref name="required"/>, or null when it covers it.</summary>
    public static string? Missing(string query, string required)
    {
        var tokens = Tokens(query);
        var inArguments = false;
        foreach (var token in tokens)
        {
            if (token == "@")
                return "an unconditional selection (directives are unsupported)";
            if (token == ":" && !inArguments)
                return "an unaliased selection (aliases are unsupported)";
            if (token is "(" or ")")
                inArguments = token == "(";
        }

        var (actualVars, actual) = Parse(tokens);
        var (requiredVars, wanted) = Parse(Tokens(required));
        foreach (var (name, type) in requiredVars)
        {
            if (actualVars.GetValueOrDefault(name) != type)
                return $"variable {name}: {type}";
        }

        return Missing(actual, wanted, "");
    }

    /// <summary>The variables <paramref name="query"/> declares non-null.</summary>
    public static IEnumerable<string> RequiredVariables(string query) =>
        Parse(Tokens(query)).Vars.Where(pair => pair.Value.EndsWith('!')).Select(pair => pair.Key[1..]);

    private static string? Missing(Node actual, Node wanted, string path)
    {
        foreach (var child in wanted.Children)
        {
            var here = $"{path}/{child.Name}";
            // GraphQL merges a field selected twice, as a fragment and its query may both do.
            var same = actual.Children.Where(c => c.Name == child.Name).ToList();
            if (same.Count == 0)
                return $"selection {here}";
            var match = new Node(child.Name, same[0].Args, [.. same.SelectMany(c => c.Children)]);
            foreach (var (arg, value) in child.Args)
            {
                if (match.Args.GetValueOrDefault(arg) != value)
                    return $"argument {here}({arg}: {value})";
            }

            if (Missing(match, child, here) is { } deeper)
                return deeper;
        }

        return null;
    }

    private static List<string> Tokens(string text) =>
        Token().Matches(text).Select(m => m.Value).Where(token => !token.StartsWith('#')).ToList();

    private static (Dictionary<string, string> Vars, Node Root) Parse(List<string> tokens)
    {
        var at = 0;
        var vars = new Dictionary<string, string>();
        var fragments = new Dictionary<string, Node>();
        Node? root = null;
        while (at < tokens.Count)
        {
            var keyword = tokens[at++];
            var name = tokens[at++];
            if (keyword == "fragment")
            {
                at += 2; // on Type
                fragments[name] = Selection(tokens, ref at);
                continue;
            }

            if (tokens[at] == "(")
            {
                at++;
                while (tokens[at] != ")")
                {
                    var variable = tokens[at];
                    at += 2; // $name :
                    var type = tokens[at++];
                    if (tokens[at] == "!")
                    {
                        type += "!";
                        at++;
                    }

                    vars[variable] = type;
                    if (tokens[at] == ",")
                        at++;
                }

                at++;
            }

            root = Selection(tokens, ref at);
        }

        var result = root ?? new Node("", [], []);
        Expand(result, fragments);
        return (vars, result);
    }

    private static Node Selection(List<string> tokens, ref int at)
    {
        var node = new Node("", [], []);
        at++; // {
        while (tokens[at] != "}")
        {
            if (tokens[at] == "...")
            {
                node.Children.Add(new Node("..." + tokens[at + 1], [], []));
                at += 2;
                continue;
            }

            var field = new Node(tokens[at++], [], []);
            if (at < tokens.Count && tokens[at] == "(")
            {
                at++;
                while (tokens[at] != ")")
                {
                    var argument = tokens[at];
                    at += 2; // name :
                    field.Args[argument] = Value(tokens, ref at);
                    if (tokens[at] == ",")
                        at++;
                }

                at++;
            }

            if (at < tokens.Count && tokens[at] == "{")
                field.Children.AddRange(Selection(tokens, ref at).Children);
            node.Children.Add(field);
        }

        at++; // }
        return node;
    }

    // One token, or a whole { … } object as its tokens; a list's brackets are not tokens.
    private static string Value(List<string> tokens, ref int at)
    {
        var start = at;
        var depth = 0;
        do
        {
            depth += tokens[at] switch { "{" => 1, "}" => -1, _ => 0 };
            at++;
        }
        while (depth > 0);
        return string.Join(' ', tokens[start..at]);
    }

    private static void Expand(Node node, Dictionary<string, Node> fragments)
    {
        foreach (var spread in node.Children.Where(c => c.Name.StartsWith("...", StringComparison.Ordinal)).ToList())
        {
            node.Children.Remove(spread);
            if (fragments.TryGetValue(spread.Name[3..], out var fragment))
                node.Children.AddRange(fragment.Children);
        }

        foreach (var child in node.Children)
            Expand(child, fragments);
    }

    [GeneratedRegex(@"#[^\r\n]*|\.\.\.|[{}():,!@]|\$?[A-Za-z_][A-Za-z0-9_]*|""[^""]*""|-?[0-9]+")]
    private static partial Regex Token();

    private sealed record Node(string Name, Dictionary<string, string> Args, List<Node> Children);
}
