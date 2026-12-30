namespace DynaDocs.Commands;

using System.Collections.Concurrent;
using System.CommandLine;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DynaDocs.Models;
using DynaDocs.Services;
using DynaDocs.Utils;

public static partial class GuardCommand
{
    internal const long SkillCommentMaxFileBytes = 8 * 1024 * 1024;

    internal static readonly TimeSpan PostWriteDeadline = TimeSpan.FromSeconds(5);

    private const string CreditNotice =
        "NOTICE: A skill file carries a credit comment. Move each credit to its upstream's file under "
        + "third-party-notices/ and delete it from the skill.";

    private const string CommentNotice =
        "NOTICE: A skill file carries a comment. Comments don't belong in skill files: they clutter the skill "
        + "for the agent reading it. Move a provenance or maintenance note to a doc, a Decision Record or the "
        + "check that relies on it, write what an agent needs as plain skill prose, and delete the rest.";

    private static bool IsPostToolUseHook(GuardContext ctx) =>
        !ctx.HasCliArgs && ctx.HookEventName == "PostToolUse";

    private static readonly TimeSpan PostWriteStdinWait = TimeSpan.FromSeconds(4);

    /// <summary>Whether the process was started as the post-write hook dydo init writes.</summary>
    public static bool IsPostWriteInvocation(string[] args) =>
        args.Length > 0 && args[0] == "guard" && args.Contains("--post-write");

    /// <summary>
    /// The post-write hook, built on a command of its own, outside the full command tree: it
    /// reports on a landed write and, for a line that command can read, exits 0 whatever happens, startup faults included.
    /// </summary>
    public static async Task<int> RunPostWriteAsync(string[] args)
    {
        try
        {
            return await CliParsing.Parse(CreatePostWrite(), args[1..]).InvokeAsync();
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"WARNING: dydo guard skipped the skill-comment check: {error.Message}");
            return ExitCodes.Success;
        }
    }

    internal static Command CreatePostWrite()
    {
        var host = new Option<string?>("--host");
        var command = new Command("guard");
        command.Options.Add(host);
        command.Options.Add(new Option<bool>("--post-write"));
        command.SetAction(parsed => AfterWrite(() => ParseInput(null, null, null, parsed.GetValue(host), PostWriteStdinWait)));
        return command;
    }

    private static int AfterWrite(Func<GuardContext> parse)
    {
        var shown = new ConcurrentQueue<SkillComment>();
        var overLimit = new ConcurrentQueue<string>();
        try
        {
            var check = Task.Run(() =>
            {
                var ctx = parse();
                ShowSkillComments(ctx, shown);
                ShowTokenNudges(ctx, overLimit);
            });
            if (!check.Wait(PostWriteDeadline))
                Console.Error.WriteLine("WARNING: dydo guard abandoned the skill-comment check: it ran past its deadline.");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"WARNING: dydo guard skipped the skill-comment check: {ex.GetBaseException().Message}");
        }

        var comments = shown.ToArray();
        var tokenLines = overLimit.ToArray();
        var notices = new[]
            {
                Notice(CreditNotice, comments.Where(c => c.IsCredit)), Notice(CommentNotice, comments.Where(c => !c.IsCredit)),
                tokenLines.Length == 0 ? null : TokenNotice + "\n" + string.Join("\n", tokenLines),
            }
            .OfType<string>()
            .ToList();
        if (notices.Count > 0)
            AddPostToolUseContext(string.Join("\n\n", notices));
        return ExitCodes.Success;
    }

    private static string? Notice(string heading, IEnumerable<SkillComment> comments)
    {
        var lines = comments.Select(c => c.Line).ToList();
        return lines.Count == 0 ? null : heading + "\n" + string.Join("\n", lines);
    }

    private readonly record struct SkillComment(string Marker, string Line, bool IsCredit);

    private static void ShowSkillComments(GuardContext ctx, ConcurrentQueue<SkillComment> shown)
    {
        var baseDir = ctx.Cwd ?? Environment.CurrentDirectory;
        var landed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var target in ctx.WriteTargets.Where(t => t.Kind != WriteTargetKind.Delete).Select(t => t.Path))
        {
            try
            {
                var path = LandedPath(Path.GetFullPath(target, baseDir));
                if (!landed.Add(path))
                    continue;
                foreach (var comment in UnshownSkillComments(path))
                {
                    try
                    {
                        if (ClaimMarker(comment.Marker))
                            shown.Enqueue(comment);
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine($"WARNING: dydo guard could not mark a skill comment shown: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"WARNING: dydo guard skipped the skill-comment check of {target}: {ex.Message}");
            }
        }
    }

    private static List<SkillComment> UnshownSkillComments(string path)
    {
        var file = new FileInfo(path);
        if (!file.Exists || file.Length is 0 or > SkillCommentMaxFileBytes)
            return [];
        var config = new ConfigService();
        var root = config.GetProjectRoot(file.DirectoryName);
        if (root == null)
            return [];
        var relative = Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/');
        if (!relative.StartsWith("skills/", StringComparison.Ordinal))
            return [];
        var text = SkillComments.Decode(File.ReadAllBytes(path));
        if (text == null)
            return [];

        var markerDir = Path.Combine(config.GetDydoRoot(root), "_system", ".local");
        return SkillComments.Find(text, relative)
            .Select(c => new SkillComment(
                Path.Combine(markerDir, "skill-comment-" + Hash(relative + "\n" + c.Text)),
                $"{relative}:{c.Line}: {SkillComments.Shown(c.Text)}",
                c.IsCredit))
            .ToList();
    }

    private static bool ClaimMarker(string marker)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
        try
        {
            using var stream = new FileStream(marker, FileMode.CreateNew, FileAccess.Write);
            return true;
        }
        catch (IOException) when (File.Exists(marker))
        {
            return false;
        }
    }

    private static string Hash(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16].ToLowerInvariant();

    private static string LandedPath(string fullPath)
    {
        var root = Path.GetPathRoot(fullPath)!;
        var current = root;
        foreach (var part in fullPath[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, part);
            FileSystemInfo info = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);
            if (info.ResolveLinkTarget(returnFinalTarget: true) is { } target)
                current = target.FullName;
        }
        return current;
    }

    private static void AddPostToolUseContext(string context)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteStartObject("hookSpecificOutput");
            json.WriteString("hookEventName", "PostToolUse");
            json.WriteString("additionalContext", context);
            json.WriteEndObject();
            json.WriteEndObject();
        }
        Console.Out.WriteLine(Encoding.UTF8.GetString(buffer.ToArray()));
    }
}
