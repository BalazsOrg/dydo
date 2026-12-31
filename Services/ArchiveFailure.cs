namespace DynaDocs.Services;

using System.ComponentModel;
using System.Text.Json;

internal static class ArchiveFailure
{
    public static bool Expected(Exception ex) => ex is IOException or InvalidDataException or UnauthorizedAccessException
        or JsonException or ArgumentException or InvalidOperationException or Win32Exception or OverflowException or FormatException;
}
