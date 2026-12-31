namespace DynaDocs.Commands;

using System.Text;
using System.Text.RegularExpressions;
using CsToml;
using CsToml.Error;
using CsToml.Values;
using DynaDocs.Serialization;

public static partial class InitCommand
{
    private static HostSetting PrepareCodexSettings(string projectRoot)
    {
        const string relativePath = ".codex/config.toml";
        var path = Path.Combine(projectRoot, ".codex", "config.toml");
        var source = StoredText.ReadBytes(path);
        var originalBytes = source ?? [];
        var document = ReadTomlDocument(originalBytes, relativePath);
        var agents = document.RootNode["agents"u8];
        var hasAgentsTable = ValidateAgentsTable(agents, relativePath);
        var original = Encoding.UTF8.GetString(originalBytes);
        var (agentsStart, agentsEnd) = FindTable(original, "agents", relativePath);
        if (hasAgentsTable && agentsStart < 0)
            throw HostSettingError(relativePath, "plain [agents] table", "quoted or otherwise ambiguous table header");

        var additions = MissingAgentSettings(agents, hasAgentsTable);
        var updated = additions.Count == 0
            ? original
            : InsertTableSettings(original, "agents", agentsStart, agentsEnd, additions);
        var (content, notice) = TurnCodexMemoriesOff(document, updated, relativePath);
        if (MissingAgentSettings(ReadTomlDocument(Encoding.UTF8.GetBytes(content), relativePath).RootNode["agents"u8], true).Count > 0)
            throw HostSettingError(relativePath, "a place in [agents] for dydo's keys", "none that is safe");
        return new HostSetting(path, source, content == original ? null : Encoding.UTF8.GetBytes(content), notice);
    }

    private static (string Content, string? Notice) TurnCodexMemoriesOff(
        TomlDocument document, string text, string relativePath)
    {
        if (IsCodexMemoriesOff(document))
            return (text, null);

        var (start, end) = FindTable(text, "features", relativePath);
        var section = start < 0 ? "" : text[start..end];
        var line = Regex.Match(section,
            @"^[ \t]*memories[ \t]*=[ \t]*(?<value>""(?:[^""\\\r\n]|\\.)*""|'[^'\r\n]*'|[^\s#]+)[^\r\n]*",
            RegexOptions.Multiline);
        var features = document.RootNode["features"u8];
        if (features.HasValue && (start < 0 || (!line.Success && features["memories"u8].HasValue)))
            throw new InvalidDataException($"Cannot edit {relativePath} safely. Write features as a plain [features] table with an unquoted memories key. Nothing was written.");
        string content;
        string? notice = null;
        if (!line.Success)
        {
            content = InsertTableSettings(text, "features", start, end, ["memories = false"]);
        }
        else
        {
            var value = line.Groups["value"];
            content = text[..start] + section[..value.Index] + "false" + section[(value.Index + value.Length)..]
                + text[end..];
            notice = MemoryOffNotice(relativePath, line.Value.Trim());
        }

        if (!IsCodexMemoriesOff(ReadTomlDocument(Encoding.UTF8.GetBytes(content), relativePath)))
            throw HostSettingError(relativePath, "features.memories in a plain [features] table", "another form");
        return (content, notice);
    }

    private static bool IsCodexMemoriesOff(TomlDocument document)
    {
        var features = document.RootNode["features"u8];
        if (!features.HasValue)
            return false;
        var memories = features["memories"u8];
        return memories.HasValue && memories.ValueType == TomlValueType.Boolean
            && memories.TryGetBool(out var on) && !on;
    }

    private static TomlDocument ReadTomlDocument(byte[] bytes, string relativePath)
    {
        try
        {
            return CsTomlSerializer.Deserialize<TomlDocument>(bytes);
        }
        catch (CsTomlSerializeException ex)
        {
            var parse = ex.ParseExceptions?.FirstOrDefault();
            var detail = parse == null
                ? ex.Message
                : $"line {parse.LineNumber}: {parse.InnerException?.Message ?? parse.Message}";
            throw HostSettingError(relativePath, "valid TOML document", $"malformed TOML ({detail})");
        }
    }

    private static bool ValidateAgentsTable(TomlDocumentNode agents, string relativePath)
    {
        var hasAgentsTable = agents.HasValue && agents.HasNodeOnly && agents.IsTableHeader;
        if (agents.HasValue && !hasAgentsTable)
            throw HostSettingError(relativePath, "explicit [agents] table", "inline, scalar, or array agents value");
        if (hasAgentsTable)
        {
            ValidateTomlInteger(relativePath, agents["max_depth"u8], "max_depth", 3);
            if (agents["max_concurrent_threads_per_session"u8].HasValue)
                ValidateTomlInteger(relativePath, agents["max_concurrent_threads_per_session"u8], "max_concurrent_threads_per_session", 16);
            else
                ValidateTomlInteger(relativePath, agents["max_threads"u8], "max_threads", 16);
            ValidateTomlEnabled(relativePath, agents["enabled"u8]);
        }
        return hasAgentsTable;
    }

    private static bool IsBetweenValues(string text, int position)
    {
        try
        {
            CsTomlSerializer.Deserialize<TomlDocument>(Encoding.UTF8.GetBytes(text[..position]));
            return true;
        }
        catch (CsTomlSerializeException)
        {
            return false;
        }
    }

    private static (int Start, int End) FindTable(string original, string name, string relativePath)
    {
        var lines = Regex.Matches(original, @"[^\r\n]*(?:\r\n|\r|\n|$)");
        var header = new Regex($@"^\[{Regex.Escape(name)}\](?:\s*#.*)?$");
        var tableStart = -1;
        var tableEnd = original.Length;
        foreach (Match lineMatch in lines)
        {
            if (lineMatch.Length == 0)
                continue;
            var line = lineMatch.Value.TrimEnd('\r', '\n').TrimStart('﻿');
            var trimmed = line.Trim();
            if (!trimmed.StartsWith('[') || !IsBetweenValues(original, lineMatch.Index))
                continue;

            if (header.IsMatch(trimmed))
            {
                if (tableStart >= 0)
                    throw HostSettingError(relativePath, $"one unambiguous [{name}] table", $"duplicate [{name}] table");
                tableStart = lineMatch.Index;
                continue;
            }
            if (tableStart >= 0 && tableEnd == original.Length)
                tableEnd = lineMatch.Index;
        }
        return (tableStart, tableEnd);
    }

    private static List<string> MissingAgentSettings(TomlDocumentNode agents, bool hasAgentsTable)
    {
        var additions = new List<string>();
        if (!hasAgentsTable || !agents["max_depth"u8].HasValue)
            additions.Add("max_depth = 3");
        if (!hasAgentsTable || (!agents["max_concurrent_threads_per_session"u8].HasValue && !agents["max_threads"u8].HasValue))
            additions.Add("max_concurrent_threads_per_session = 16");
        return additions;
    }

    private static string InsertTableSettings(string original, string table, int tableStart, int tableEnd,
        List<string> additions)
    {
        var newline = original.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        if (tableStart < 0)
        {
            var separator = "";
            if (original.Length > 0)
                separator = original.EndsWith("\n", StringComparison.Ordinal) ||
                            original.EndsWith("\r", StringComparison.Ordinal) ? newline : newline + newline;
            return original + separator + $"[{table}]" + newline + string.Join(newline, additions) + newline;
        }
        var contentEnd = original[..tableEnd].TrimEnd('\r', '\n').Length;
        var lineEnd = original.AsSpan(contentEnd, tableEnd - contentEnd) switch
        {
            ['\r', '\n', ..] => contentEnd + 2,
            ['\n', ..] or ['\r', ..] => contentEnd + 1,
            _ => contentEnd
        };
        var prefix = original[..lineEnd];
        var suffix = original[lineEnd..];
        var joiner = prefix.EndsWith("\n", StringComparison.Ordinal) ||
                     prefix.EndsWith("\r", StringComparison.Ordinal) ? "" : newline;
        return prefix + joiner + string.Join(newline, additions) + newline + suffix;
    }

    private static void ValidateTomlInteger(string path, TomlDocumentNode node, string key, int minimum)
    {
        if (!node.HasValue)
            return;
        if (node.ValueType != TomlValueType.Integer || !node.TryGetInt64(out var value) || value < minimum)
            throw HostSettingError(path, $"agents.{key} integer >= {minimum}", $"agents.{key} has incompatible or lower value");
    }

    private static void ValidateTomlEnabled(string path, TomlDocumentNode node)
    {
        if (!node.HasValue)
            return;
        if (node.ValueType != TomlValueType.Boolean || !node.TryGetBool(out var enabled) || !enabled)
            throw HostSettingError(path, "agents.enabled = true or absent", "agents.enabled has incompatible or false value");
    }
}
