namespace DynaDocs.Tests;

using System.Text;

internal static class PreservedText
{
    public static string Read(string path) => Encoding.UTF8.GetString(File.ReadAllBytes(path));

    public static bool HasBom(string path) => File.ReadAllBytes(path) is [0xEF, 0xBB, 0xBF, ..];

    public static void AssertLinesKeptInOrder(string original, string result)
    {
        var lines = Lines(result);
        var next = 0;
        foreach (var line in Lines(original))
        {
            var at = Array.FindIndex(lines, next, candidate => candidate == line || candidate == line + ",");
            Assert.True(at >= 0, $"Original line lost or changed: {line}");
            next = at + 1;
        }
    }

    private static string[] Lines(string text) => text.Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
}
