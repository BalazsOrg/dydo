namespace DynaDocs.Tests.Integration.Archive;

using System.Runtime.InteropServices;

/// <summary>The Linux calls that make a FIFO, a hard link and an extended attribute; each must succeed.</summary>
internal static class NativeFiles
{
    public static void Fifo(string path) => Check(MkFifo(path, 0x180), "mkfifo", path);

    public static void HardLink(string existing, string path) => Check(Link(existing, path), "link", path);

    public static void Attribute(string path) => Check(SetXattr(path, "user.dydo-test", [1, 2, 3], 3, 0), "setxattr", path);

    /// <summary>
    /// The file type bits (S_IFMT) and link count of <paramref name="path"/>, not following a link,
    /// read without opening it: a FIFO would block an open for reading until a writer came.
    /// </summary>
    public static (int Type, uint Links) Stat(string path)
    {
        var data = new byte[256];
        Check(Statx(-100, path, 0x100, 0x7ff, data), "statx", path);
        return (BitConverter.ToUInt16(data, 28) & 0xf000, BitConverter.ToUInt32(data, 16));
    }

    private static void Check(int result, string call, string path)
    {
        if (result != 0)
            throw new InvalidOperationException($"{call} failed for {path}: errno {Marshal.GetLastPInvokeError()}");
    }

    [DllImport("libc", EntryPoint = "statx", SetLastError = true)]
    private static extern int Statx(int directory, [MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags, uint mask, [Out] byte[] data);

    [DllImport("libc", EntryPoint = "mkfifo", SetLastError = true)]
    private static extern int MkFifo([MarshalAs(UnmanagedType.LPUTF8Str)] string path, uint mode);

    [DllImport("libc", EntryPoint = "link", SetLastError = true)]
    private static extern int Link([MarshalAs(UnmanagedType.LPUTF8Str)] string existing, [MarshalAs(UnmanagedType.LPUTF8Str)] string path);

    [DllImport("libc", EntryPoint = "setxattr", SetLastError = true)]
    private static extern int SetXattr([MarshalAs(UnmanagedType.LPUTF8Str)] string path, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, byte[] value, ulong size, int flags);
}
