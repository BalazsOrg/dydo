namespace DynaDocs.Services.GuardClient;

using System.Buffers.Binary;
using System.Text;

/// <summary>
/// The wire format, small enough for a Native AOT client to read and write by hand. Every message is a
/// frame: a 4-byte little-endian length, then that many bytes. All integers are little-endian; a string
/// is a 4-byte byte count, then UTF-8.
/// <code>
/// call  = u32 protocol, str dydoVersion, str cwd, str culture, str uiCulture,
///         u32 argc, str × argc, u32 envc, (str name, str value) × envc, str stdin
/// reply = u32 protocol, u8 status, u8 retiring, i32 exitCode, str stdout, str stderr
/// status = u32 protocol, u8 retiring, i64 busyForMs   (on the liveness endpoint; busyForMs is -1 when idle)
/// </code>
/// A reply always starts with the protocol and status, so a client of any version can read a refusal.
/// A retiring of 1 says the daemon exits after this reply, or, in a status, takes no more calls: the next call needs a
/// new daemon.
/// </summary>
public static class GuardDaemonProtocol
{
    public const uint Version = 1;

    // A frame past this is refused unread; the client runs the guard itself.
    public const int MaxFrameBytes = 256 * 1024 * 1024;

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public static Task WriteCallAsync(Stream stream, GuardCall call, CancellationToken cancel = default)
    {
        var body = new FrameWriter();
        body.UInt(Version);
        body.Str(call.DydoVersion);
        body.Str(call.Cwd);
        body.Str(call.Culture);
        body.Str(call.UiCulture);
        body.UInt((uint)call.Argv.Count);
        foreach (var argument in call.Argv)
            body.Str(argument);
        body.UInt((uint)call.Environment.Count);
        foreach (var (name, value) in call.Environment)
        {
            body.Str(name);
            body.Str(value);
        }
        body.Str(call.Stdin);
        return body.SendAsync(stream, cancel);
    }

    /// <summary>
    /// The next call on <paramref name="stream"/>; null when the peer closed before sending one.
    /// A call of another protocol comes back as a call whose version names that protocol.
    /// </summary>
    public static async Task<GuardCall?> ReadCallAsync(Stream stream, CancellationToken cancel = default)
    {
        var frame = await ReadFrameAsync(stream, cancel);
        if (frame == null)
            return null;

        var body = new FrameReader(frame);
        var protocol = body.UInt();
        if (protocol != Version)
            return new GuardCall($"protocol {protocol}", [], "", [], "", "", "");

        var dydoVersion = body.Str();
        var cwd = body.Str();
        var culture = body.Str();
        var uiCulture = body.Str();
        var argv = new string[body.Count()];
        for (var i = 0; i < argv.Length; i++)
            argv[i] = body.Str();
        var environment = new KeyValuePair<string, string>[body.Count()];
        for (var i = 0; i < environment.Length; i++)
            environment[i] = new(body.Str(), body.Str());
        var stdin = body.Str();
        body.End();
        return new GuardCall(dydoVersion, argv, cwd, environment, culture, uiCulture, stdin);
    }

    public static Task WriteReplyAsync(Stream stream, GuardReply reply, CancellationToken cancel = default)
    {
        var body = new FrameWriter();
        body.UInt(Version);
        body.Byte((byte)reply.Status);
        body.Byte(reply.Retiring ? (byte)1 : (byte)0);
        body.UInt(unchecked((uint)reply.ExitCode));
        body.Str(reply.Stdout);
        body.Str(reply.Stderr);
        return body.SendAsync(stream, cancel);
    }

    public static async Task<GuardReply> ReadReplyAsync(Stream stream, CancellationToken cancel = default)
    {
        var frame = await ReadFrameAsync(stream, cancel)
            ?? throw new InvalidDataException("The guard daemon closed the connection without a reply.");
        var body = new FrameReader(frame);
        var protocol = body.UInt();
        var status = (GuardReplyStatus)body.Byte();
        if (protocol != Version)
            return status == GuardReplyStatus.VersionMismatch
                ? new GuardReply(status, 0, "", $"The guard daemon speaks protocol {protocol}.", Retiring: true)
                : throw new InvalidDataException($"The guard daemon speaks protocol {protocol}, not {Version}.");
        var retiring = body.Byte() != 0;
        var exitCode = unchecked((int)body.UInt());
        var stdout = body.Str();
        var stderr = body.Str();
        body.End();
        return new GuardReply(status, exitCode, stdout, stderr, retiring);
    }

    public static Task WriteStatusAsync(Stream stream, GuardDaemonStatus status, CancellationToken cancel = default)
    {
        var body = new FrameWriter();
        body.UInt(Version);
        body.Byte(status.Retiring ? (byte)1 : (byte)0);
        body.ULong(unchecked((ulong)(status.BusyFor is { } busy ? (long)busy.TotalMilliseconds : -1)));
        return body.SendAsync(stream, cancel);
    }

    public static async Task<GuardDaemonStatus> ReadStatusAsync(Stream stream, CancellationToken cancel = default)
    {
        var frame = await ReadFrameAsync(stream, cancel)
            ?? throw new InvalidDataException("The guard daemon closed its liveness probe without an answer.");
        var body = new FrameReader(frame);
        var protocol = body.UInt();
        if (protocol != Version)
            throw new InvalidDataException($"The guard daemon speaks protocol {protocol}, not {Version}.");
        var retiring = body.Byte() != 0;
        var busyForMs = unchecked((long)body.ULong());
        body.End();
        return new GuardDaemonStatus(retiring, busyForMs < 0 ? null : TimeSpan.FromMilliseconds(busyForMs));
    }

    private static async Task<byte[]?> ReadFrameAsync(Stream stream, CancellationToken cancel)
    {
        var header = new byte[4];
        var read = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancel);
        if (read == 0)
            return null;
        if (read < header.Length)
            throw new InvalidDataException("The frame header ended early.");

        var length = BinaryPrimitives.ReadUInt32LittleEndian(header);
        if (length > MaxFrameBytes)
            throw new InvalidDataException($"A frame of {length} bytes is over the {MaxFrameBytes}-byte limit.");
        var frame = new byte[length];
        await stream.ReadExactlyAsync(frame, cancel);
        return frame;
    }

    private sealed class FrameWriter
    {
        private readonly MemoryStream _body = new();

        public void Byte(byte value) => _body.WriteByte(value);

        public void UInt(uint value)
        {
            Span<byte> bytes = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
            _body.Write(bytes);
        }

        public void ULong(ulong value)
        {
            Span<byte> bytes = stackalloc byte[8];
            BinaryPrimitives.WriteUInt64LittleEndian(bytes, value);
            _body.Write(bytes);
        }

        public void Str(string value)
        {
            var bytes = Utf8.GetBytes(value);
            UInt((uint)bytes.Length);
            _body.Write(bytes);
        }

        public async Task SendAsync(Stream stream, CancellationToken cancel)
        {
            if (_body.Length > MaxFrameBytes)
                throw new InvalidDataException($"A frame of {_body.Length} bytes is over the {MaxFrameBytes}-byte limit.");
            var header = new byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(header, (uint)_body.Length);
            await stream.WriteAsync(header, cancel);
            await stream.WriteAsync(_body.GetBuffer().AsMemory(0, (int)_body.Length), cancel);
            await stream.FlushAsync(cancel);
        }
    }

    private sealed class FrameReader(byte[] frame)
    {
        private int _at;

        public byte Byte() => Take(1)[0];

        public uint UInt() => BinaryPrimitives.ReadUInt32LittleEndian(Take(4));

        public ulong ULong() => BinaryPrimitives.ReadUInt64LittleEndian(Take(8));

        // A count of items that each take at least four bytes, so it can never be larger than what is left.
        public int Count()
        {
            var count = UInt();
            return count <= (uint)(frame.Length - _at) / 4
                ? (int)count
                : throw new InvalidDataException($"A count of {count} is larger than the frame.");
        }

        public string Str()
        {
            var length = UInt();
            return length <= (uint)(frame.Length - _at)
                ? Utf8.GetString(Take((int)length))
                : throw new InvalidDataException($"A string of {length} bytes is larger than the frame.");
        }

        public void End()
        {
            if (_at != frame.Length)
                throw new InvalidDataException($"The frame has {frame.Length - _at} bytes after its last field.");
        }

        private ReadOnlySpan<byte> Take(int count)
        {
            if (count > frame.Length - _at)
                throw new InvalidDataException("The frame ended early.");
            var span = frame.AsSpan(_at, count);
            _at += count;
            return span;
        }
    }
}
