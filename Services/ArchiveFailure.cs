namespace DynaDocs.Services;

using System.ComponentModel;
using System.Text.Json;

/// <summary>What an archive run meets in practice and answers with a refusal instead of a crash.</summary>
internal static class ArchiveFailure
{
    // ArgumentException is how .NET reports a file larger than the file system allows.
    public static bool Expected(Exception ex) => ex is IOException or InvalidDataException or UnauthorizedAccessException
        or JsonException or ArgumentException or InvalidOperationException or Win32Exception or OverflowException or FormatException;
}
