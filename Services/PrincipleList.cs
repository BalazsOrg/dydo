namespace DynaDocs.Services;

using System.Text.RegularExpressions;
using DynaDocs.Models;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

internal sealed class PrincipleList
{
    private const int IndexLimit = 1 << 20;
    private const string SkillsFolder = "skills/engineering";

    private readonly string _name;
    private readonly string _projectRoot;
    private readonly HashSet<string> _active = new(StringComparer.Ordinal);
    private readonly HashSet<string> _retired = new(StringComparer.Ordinal);
    private readonly List<(string Name, string Content)> _sources = [];
    private readonly List<string> _gaps = [];

    public bool Exists { get; private set; }

    private string Skill => $"{SkillsFolder}/{_name}-principles";

    private PrincipleList(string name, string projectRoot) => (_name, _projectRoot) = (name, projectRoot);

    public static ILookup<string, DocFile> ByTitle(IEnumerable<DocFile> docs) =>
        docs.Where(doc => doc.Title != null).ToLookup(doc => TitleKey(doc.Title!), StringComparer.OrdinalIgnoreCase);

    public static HashSet<string> Names(string projectRoot, ILookup<string, DocFile> docs)
    {
        var skills = new DirectoryInfo(Path.Combine(projectRoot, SkillsFolder));
        var everything = new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = true };
        var titles = docs.Select(doc => doc.Key).Concat(skills.Exists ? skills.EnumerateFileSystemInfos("*", everything).Select(entry => entry.Name) : []);
        return (from title in titles
                from ending in (string[])["-Principles", "-Axioms", "-Retired-Principles"]
                where title.EndsWith(ending, StringComparison.OrdinalIgnoreCase)
                select title[..^ending.Length]).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public static PrincipleList Read(string name, string projectRoot, ILookup<string, DocFile> docs)
    {
        var list = new PrincipleList(name, projectRoot);
        list.ReadIndex();
        list.ReadDocument(docs, $"{name} Axioms", list.ReadAxioms);
        list.ReadDocument(docs, $"{name} Retired Principles", list.ReadRegister);
        foreach (var reference in docs[TitleKey($"{name} Principles")])
        {
            list._active.UnionWith(Headings(reference).Select(heading => heading.Text).Where(list.IsSlug));
            if (reference.ParseError != null) list._gaps.Add($"the document titled '{name} Principles' has a part dydo does not read");
        }
        list.Exists |= list._active.Count > 0;
        return list;
    }

    public bool Declares(string slug) => _active.Contains(slug);

    public bool Retired(string slug) => _retired.Contains(slug);

    public IEnumerable<string> Doubts(string slug)
    {
        var mention = new Regex($@"(?<![a-z0-9-]){Regex.Escape(slug)}(?![a-z0-9-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        var leaf = $"{Skill}/resources/{slug}.md";
        return _gaps
            .Concat(_sources.Where(source => mention.IsMatch(source.Content)).Select(source => $"{source.Name} mentions it, but has no entry dydo reads with that spelling"))
            .Concat(File.Exists(Path.Combine(_projectRoot, leaf))
                ? [$"{leaf} has no entry dydo reads in the index; it reads only top-level '- [{slug}](resources/{slug}.md)' entries"] : []);
    }

    private void ReadIndex()
    {
        var path = Skill + "/SKILL.md";
        var file = Path.Combine(_projectRoot, path);
        Exists = File.Exists(file);
        if (!Exists)
        {
            _gaps.Add($"{path} is missing");
            return;
        }
        try
        {
            using var reader = new StreamReader(file);
            var buffer = new char[IndexLimit];
            var content = new string(buffer, 0, reader.ReadBlock(buffer));
            _sources.Add((path, content));
            if (!ReadGroups(content) || reader.Read() >= 0) _gaps.Add($"{path} has a part dydo does not read");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _gaps.Add($"{path} cannot be opened");
        }
    }

    private bool ReadGroups(string content)
    {
        MarkdownDocument body;
        try
        {
            body = Body(content);
        }
        catch (ArgumentException)
        {
            return false;
        }
        _active.UnionWith(body.OfType<ListBlock>().SelectMany(block => block.OfType<ListItemBlock>()).Select(IndexSlug).OfType<string>());
        var groups = body.SkipWhile(block => block is not HeadingBlock { Level: 2 }).ToList();
        return groups.Count > 0 && body.Take(body.Count - groups.Count).All(block => block is HeadingBlock or ParagraphBlock or CodeBlock)
            && groups.All(IsGroupPart);
    }

    private bool IsGroupPart(Block block) => block is HeadingBlock { Level: 2 } ||
        block is ListBlock list && list.All(item => item is ListItemBlock { Count: 1 } entry && IndexSlug(entry) != null);

    private string? IndexSlug(ListItemBlock item) =>
        item.FirstOrDefault() is ParagraphBlock { Inline.FirstChild: LinkInline { FirstChild: LiteralInline label } link } &&
        label.Content.ToString() is var slug && IsSlug(slug) && link.Url == $"resources/{slug}.md" ? slug : null;

    private void ReadDocument(ILookup<string, DocFile> docs, string title, Func<DocFile, bool> read)
    {
        var name = $"the document titled '{title}'";
        var documents = docs[TitleKey(title)].ToList();
        var complete = true;
        foreach (var document in documents) complete &= read(document);
        Exists |= documents.Count > 0;
        if (documents.Count != 1)
        {
            _gaps.Add(documents.Count == 0 ? $"dydo does not find {name}" : $"{name} exists {documents.Count} times");
            return;
        }
        _sources.Add((name, documents[0].Content));
        if (!complete) _gaps.Add($"{name} has a part dydo does not read");
    }

    private bool ReadAxioms(DocFile document)
    {
        var axioms = Headings(document).Where(heading => heading.Level > 1 && heading.Text != "Related").ToList();
        var slugs = axioms.Where(heading => heading.Level == 2 && IsSlug(heading.Text)).Select(heading => heading.Text).ToList();
        _active.UnionWith(slugs);
        return slugs.Count > 0 && slugs.Count == axioms.Count;
    }

    private bool ReadRegister(DocFile document)
    {
        var rows = document.Content.Split('\n').Select(line => line.Trim()).Where(line => line.StartsWith('|'))
            .Select(line => line.Split('|', StringSplitOptions.TrimEntries)[1].Trim('`')).ToList();
        var retired = rows.Skip(2).ToList();
        _retired.UnionWith(retired.Where(IsSlug));
        return rows is ["Slug", ['-', '-', '-', ..], ..] && retired.All(IsSlug);
    }

    private static IEnumerable<(int Level, string Text)> Headings(DocFile document) =>
        (document.ParseError == null ? Body(document.Content) : []).OfType<HeadingBlock>()
        .Select(heading => (heading.Level, heading.Inline?.FirstChild is LiteralInline { NextSibling: null } text ? text.Content.ToString() : ""));

    private static MarkdownDocument Body(string content) => Markdown.Parse(FrontmatterExtractor.MarkdownBody(content));

    private static string TitleKey(string title) => title.Replace(' ', '-');

    private bool IsSlug(string text) => text.StartsWith(_name + "-", StringComparison.Ordinal) &&
        text.All(letter => char.IsAsciiLetterLower(letter) || char.IsAsciiDigit(letter) || letter == '-');
}
