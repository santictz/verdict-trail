using System.Runtime.InteropServices;
using System.Text;

namespace VerdictTrail.Workspace;

/// <summary>
/// The only place that reads where a link leads. .NET gives the target as text, with U+FFFD in the place of each byte that is not
/// valid UTF-8, which is another target (ADR-020).
/// </summary>
internal static class SymbolicLink
{
    private const int NotFound = 2, NotAFolder = 20, NotALink = 22;

    private static readonly UTF8Encoding Strict = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <returns>Null when there is no link there.</returns>
    /// <exception cref="UnreadableLinkException">It is not valid UTF-8, or the system did not let read it.</exception>
    public static string? TargetOf(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            // There it is UTF-16, which can have half of a pair.
            return new FileInfo(path).LinkTarget is { } text
                ? IsValid(text) ? text : throw new UnreadableLinkException(path, isNotUtf8: true)
                : null;
        }

        return BytesOf(path) is { } target
            ? TextOf(target) ?? throw new UnreadableLinkException(path, isNotUtf8: true)
            : null;
    }

    /// <summary>The text of a path or of a target, or null when it is not valid UTF-8.</summary>
    public static string? TextOf(ReadOnlySpan<byte> bytes)
    {
        try
        {
            return Strict.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    private static bool IsValid(string text)
    {
        try
        {
            _ = Strict.GetByteCount(text);
            return true;
        }
        catch (EncoderFallbackException)
        {
            return false;
        }
    }

    private static byte[]? BytesOf(string path)
    {
        byte[] name = [.. Encoding.UTF8.GetBytes(path), 0];
        for (var size = 256; ; size *= 2)
        {
            var buffer = new byte[size];
            var length = (int)readlink(name, buffer, size);
            if (length < 0)
            {
                return Marshal.GetLastPInvokeError() is NotFound or NotAFolder or NotALink
                    ? null
                    : throw new UnreadableLinkException(path, isNotUtf8: false);
            }

            // It does not say when it cuts the target, so a full buffer can be a part of it.
            if (length < size) return buffer[..length];
        }
    }

    [DllImport("libc", SetLastError = true)]
    private static extern nint readlink(byte[] path, byte[] buffer, nint size);
}

/// <summary>A link that leads nobody knows where. The message has no path, because this one is absolute.</summary>
internal sealed class UnreadableLinkException(string path, bool isNotUtf8)
    : IOException(isNotUtf8 ? "The target of a symbolic link is not valid UTF-8." : "A symbolic link cannot be read.")
{
    public string Path { get; } = path;

    public bool IsNotUtf8 { get; } = isNotUtf8;
}
