namespace DynaDocs.Commands;

using DynaDocs.Models;
using DynaDocs.Serialization;
using DynaDocs.Services;
using DynaDocs.Utils;

internal static class FixFileHandler
{
    public static (List<string> renamed, List<string> conflicts) FixNaming(List<DocFile> docs, string root, DocScanner scanner)
    {
        var renamed = new List<string>();
        var conflicts = new List<string>();

        var inbound = new Lazy<ILookup<string, string>>(InboundLinks);
        foreach (var doc in docs)
        {
            if (doc.ParseError != null || PathUtils.IsKebabCase(doc.FileName))
                continue;

            if (Undecodable(doc) is { } reason)
            {
                conflicts.Add(reason);
                continue;
            }

            if (PathUtils.SuggestFileName(doc.FileName) is not { } newName)
            {
                conflicts.Add($"{doc.RelativePath} - Choose a kebab-case filename manually.");
                continue;
            }
            var newPath = Path.Combine(Path.GetDirectoryName(doc.FilePath)!, newName);

            if (scanner.Excluded(root, newPath))
            {
                conflicts.Add($"{doc.RelativePath} - Rename destination is excluded: {newName}");
                continue;
            }

            var sources = inbound.Value[Path.GetFullPath(doc.FilePath)]
                .Concat(inbound.Value[Path.GetFileNameWithoutExtension(doc.FileName)]).Distinct().ToList();
            if (sources.Count > 0)
            {
                conflicts.Add($"{doc.RelativePath} - Rename would break links from {string.Join(", ", sources)}");
                continue;
            }

            if (File.Exists(newPath) && !PathContainment.ScopeSame(doc.FilePath, newPath))
            {
                conflicts.Add($"{doc.RelativePath} - Rename conflict: {newName} already exists");
                continue;
            }

            try
            {
                File.Move(doc.FilePath, newPath);
                ConsoleOutput.WriteSuccess($"  ✓ Renamed {doc.FileName} -> {newName}");
                renamed.Add(newPath);
            }
            catch (IOException ex)
            {
                conflicts.Add($"{doc.RelativePath} - Rename failed: {ex.Message}");
            }
        }

        return (renamed, conflicts);
    }

    private static ILookup<string, string> InboundLinks()
    {
        var project = DocsFolder.ProjectDirectory(Environment.CurrentDirectory);
        var links = new List<(string Target, string Source)>();
        foreach (var file in ProjectMarkdown(project))
        {
            var relative = Path.GetRelativePath(project, file);
            foreach (var link in ReadLinks(file))
            {
                if (link.Type == LinkType.External || link.Target.Length == 0) continue;
                var target = link.Type == LinkType.Wikilink
                    ? WikiName(link.Target)
                    : Path.GetFullPath(link.Target, Path.GetDirectoryName(file)!);
                links.Add((target, $"{relative}:{link.LineNumber}"));
            }
        }
        return links.ToLookup(pair => pair.Target, pair => pair.Source, StringComparer.OrdinalIgnoreCase);
    }

    private static IEnumerable<string> ProjectMarkdown(string project)
    {
        var pending = new Stack<string>();
        pending.Push(project);
        while (pending.TryPop(out var folder))
        {
            FileSystemInfo[] entries;
            try { entries = new DirectoryInfo(folder).GetFileSystemInfos(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                ConsoleOutput.WriteWarning($"Could not check incoming links in {folder}: {ex.Message}");
                continue;
            }

            foreach (var entry in entries)
            {
                if (entry.Name == ".git" || entry.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
                if (entry is DirectoryInfo) pending.Push(entry.FullName);
                else if (entry.Extension.Equals(".md", StringComparison.OrdinalIgnoreCase)) yield return entry.FullName;
            }
        }
    }

    private static List<LinkInfo> ReadLinks(string file)
    {
        try { return LinkExtractor.Extract(File.ReadAllText(file), includeReferences: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            ConsoleOutput.WriteWarning($"Could not check incoming links in {file}: {ex.Message}");
            return [];
        }
    }

    private static string WikiName(string target) =>
        target.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
            ? Path.GetFileNameWithoutExtension(target) : Path.GetFileName(target);

    public static (int converted, List<string> manualFixes, List<string> undecodable) FixWikilinks(List<DocFile> docsToFix, List<DocFile> resolutionCorpus)
    {
        var linkResolver = new LinkResolver();
        var linksConverted = 0;
        var manualFixes = new List<string>();
        var linked = docsToFix.Where(doc => PathUtils.IsKebabCase(doc.FileName)
            && doc.Links.Any(l => l.Type == LinkType.Wikilink)).ToList();
        var undecodable = linked.Select(Undecodable).OfType<string>().ToList();

        foreach (var doc in linked.Where(doc => Undecodable(doc) == null))
        {
            var wikilinks = doc.Links.Where(l => l.Type == LinkType.Wikilink).ToList();
            var rewritten = new System.Text.StringBuilder(doc.Content.Length);
            var labels = new List<(int Start, int End, bool AfterUnresolved)>();
            var unresolvedEnd = -1;
            var unchangedStart = 0;

            foreach (var link in wikilinks)
            {
                if (WikilinkDestination(doc, link, resolutionCorpus, linkResolver) is { } destination)
                {
                    var label = string.Concat(link.DisplayText.Select(c =>
                        @"\[]*_`<&".Contains(c) ? "\\" + c : c.ToString()));
                    rewritten.Append(doc.Content, unchangedStart, link.WikilinkOffset - unchangedStart);
                    LinkExtractor.EscapeImagePrefix(rewritten, doc.Content, link.WikilinkOffset);
                    labels.Add((rewritten.Length, rewritten.Length + label.Length + 1,
                        link.WikilinkOffset == unresolvedEnd));
                    rewritten.Append($"[{label}]({destination})");
                    unchangedStart = link.WikilinkOffset + link.RawText.Length;
                    linksConverted++;
                }
                else
                {
                    unresolvedEnd = link.WikilinkOffset + link.RawText.Length;
                    var reason = link.Anchor == null ? "Ambiguous wikilink" : "Cannot resolve wikilink to heading";
                    manualFixes.Add($"{doc.RelativePath} - {reason}: {link.RawText}");
                }
            }

            if (unchangedStart > 0)
            {
                rewritten.Append(doc.Content.AsSpan(unchangedStart));
                LinkExtractor.EscapeReferenceCollisions(rewritten, labels);
                WriteRepair(doc, rewritten.ToString());
            }
        }

        return (linksConverted, manualFixes, undecodable);
    }

    private static string? WikilinkDestination(DocFile source, LinkInfo link, List<DocFile> docs, LinkResolver resolver)
    {
        var path = resolver.FindFileByName(link.Target + ".md", docs);
        if (path == null) return null;
        var relative = PathUtils.GetRelativePath(source.RelativePath, path);
        var destination = string.Join('/', relative.Split('/').Select(Uri.EscapeDataString));
        if (link.Anchor == null) return destination;

        var anchor = AnchorExtractor.GenerateAnchor(link.Anchor);
        var target = docs.First(doc => doc.RelativePath == path);
        return target.Anchors.Contains(anchor) ? destination + "#" + Uri.EscapeDataString(anchor) : null;
    }

    private static void WriteRepair(DocFile doc, string text)
    {
        var original = StoredText.Read(doc.FilePath);
        if (original is not { Exact: true } || File.ReadAllText(doc.FilePath) != doc.Content)
            throw new IOException($"{doc.FilePath} changed during repair.");
        StoredText.Replace(doc.FilePath, original, text);
    }

    private static string? Undecodable(DocFile doc) =>
        StoredText.Read(doc.FilePath) is { Exact: false } stored
            ? $"{doc.RelativePath} - Left as it was: it holds bytes that are not {stored.Encoding.WebName}. Save it as UTF-8, then repeat your original 'dydo fix' command in the same directory, keeping the same file or folder argument if you gave one."
            : null;

    public static List<string> FindManualFixes(List<DocFile> docs)
    {
        var manualFixNeeded = new List<string>();

        foreach (var doc in docs)
        {
            if (doc.ParseError != null)
                manualFixNeeded.Add($"{doc.RelativePath} - {doc.ParseError}");
            if (!doc.HasFrontmatter)
                manualFixNeeded.Add($"{doc.RelativePath} - Add frontmatter");
        }

        return manualFixNeeded;
    }
}
