namespace DynaDocs.Services;

using DynaDocs.Models;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

internal sealed class PrincipleList
{
    private readonly string _prefix;

    public HashSet<string> Active { get; } = new(StringComparer.Ordinal);
    public HashSet<string> Retired { get; } = new(StringComparer.Ordinal);
    public List<string> Gaps { get; } = [];
    public bool Exists { get; private set; }

    private PrincipleList(string name) => _prefix = name + "-";

    public static PrincipleList Read(string name, string projectRoot, List<DocFile> docs)
    {
        var list = new PrincipleList(name);
        list.ReadIndex(projectRoot, $"skills/engineering/{name}-principles/SKILL.md");
        list.ReadDocs(docs, $"{name} Axioms", list.ReadAxioms);
        list.ReadDocs(docs, $"{name} Retired Principles", list.ReadRegister);
        foreach (var reference in Titled(docs, $"{name} Principles"))
            list.Active.UnionWith(list.Headings(reference).Select(heading => heading.Text).Where(list.IsSlug));
        list.Exists |= list.Active.Count > 0;
        return list;
    }

    private void ReadIndex(string projectRoot, string path)
    {
        var complete = false;
        try
        {
            var body = Body(File.ReadAllText(Path.Combine(projectRoot, path)));
            Exists = true;
            var entries = body.OfType<ListBlock>().SelectMany(block => block.OfType<ListItemBlock>()).Select(IndexSlug).ToList();
            Active.UnionWith(entries.OfType<string>());
            complete = entries.Count > 0 && !entries.Contains(null);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Exists |= error is not (FileNotFoundException or DirectoryNotFoundException);
        }
        if (!complete) Gaps.Add(path);
    }

    private string? IndexSlug(ListItemBlock item) =>
        item.FirstOrDefault() is ParagraphBlock { Inline.FirstChild: LinkInline { FirstChild: LiteralInline label } link } &&
        label.Content.ToString() is var slug && IsSlug(slug) && link.Url == $"resources/{slug}.md" ? slug : null;

    private void ReadDocs(List<DocFile> docs, string title, Func<DocFile, bool> read)
    {
        var sources = Titled(docs, title).ToList();
        Exists |= sources.Count > 0;
        if (sources.Count(read) != 1 || sources.Count > 1) Gaps.Add($"the document titled '{title}'");
    }

    private bool ReadAxioms(DocFile doc)
    {
        var axioms = Headings(doc).Where(heading => heading.Level == 2 && heading.Text != "Related").Select(heading => heading.Text).ToList();
        Active.UnionWith(axioms.Where(IsSlug));
        return axioms.Count > 0 && axioms.All(IsSlug);
    }

    private bool ReadRegister(DocFile doc)
    {
        var rows = doc.Content.Split('\n').Select(line => line.Trim()).Where(line => line.StartsWith('|'))
            .Select(line => line.Split('|', StringSplitOptions.TrimEntries)[1].Trim('`')).ToList();
        var retired = rows.Skip(2).ToList();
        Retired.UnionWith(retired.Where(IsSlug));
        return rows is ["Slug", ['-', '-', '-', ..], ..] && retired.All(IsSlug);
    }

    private static IEnumerable<DocFile> Titled(List<DocFile> docs, string title) =>
        docs.Where(doc => doc.Title?.Replace(' ', '-').Equals(title.Replace(' ', '-'), StringComparison.OrdinalIgnoreCase) == true);

    private IEnumerable<(int Level, string Text)> Headings(DocFile doc) => Body(doc.Content).OfType<HeadingBlock>()
        .Select(heading => (heading.Level, heading.Inline?.FirstChild is LiteralInline { NextSibling: null } text ? text.Content.ToString() : ""));

    private static MarkdownDocument Body(string content) => Markdown.Parse(FrontmatterExtractor.MarkdownBody(content));

    private bool IsSlug(string text) => text.StartsWith(_prefix, StringComparison.Ordinal) &&
        text.All(letter => char.IsAsciiLetterLower(letter) || char.IsAsciiDigit(letter) || letter == '-');
}
