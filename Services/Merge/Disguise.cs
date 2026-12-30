namespace DynaDocs.Services.Merge;

using System.Globalization;
using System.Text;

internal static class Disguise
{
    public static bool IsInvisible(Rune one) => Rune.GetUnicodeCategory(one) == UnicodeCategory.Format || one.Value
        is 0x034F or 0x115F or 0x1160 or 0x17B4 or 0x17B5 or (>= 0x180B and <= 0x180F) or 0x2065 or 0x3164
        or (>= 0xFE00 and <= 0xFE0F) or 0xFFA0 or (>= 0xFFF0 and <= 0xFFF8) or (>= 0xE0000 and <= 0xE0FFF);

    public static string Undone(string path) =>
        string.Concat(path.EnumerateRunes().Where(one => !IsInvisible(one)).Select(one => one.Value switch
        {
            0x017F => "s",
            0x212A => "k",
            0x00DF or 0x1E9E => "ss",
            0xFB00 => "ff",
            0xFB01 => "fi",
            0xFB02 => "fl",
            0xFB03 => "ffi",
            0xFB04 => "ffl",
            0xFB05 or 0xFB06 => "st",
            _ => one.ToString()
        }));
}
