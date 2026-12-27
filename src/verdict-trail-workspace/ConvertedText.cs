using System.Security.Cryptography;

namespace VerdictTrail.Workspace;

/// <summary>
/// The only conversion of a file that is not a change: every LF of an approved text as CRLF, which is what Git for Windows
/// writes on checkout. See specs/agent-workflow/approved-checks.md.
/// </summary>
internal static class ConvertedText
{
    /// <summary>The converted content, or null when Git would leave the approved one as it is.</summary>
    public static byte[]? Of(byte[] approved)
    {
        if (approved.AsSpan().ContainsAny((byte)'\r', (byte)0) || !approved.AsSpan().Contains((byte)'\n')) return null;

        var converted = new List<byte>(approved.Length + (approved.Length / 16));
        foreach (var value in approved)
        {
            if (value == '\n') converted.Add((byte)'\r');
            converted.Add(value);
        }

        return [.. converted];
    }

    /// <summary>Whether the content is the approved one, as it is or converted.</summary>
    public static bool IsAsApproved(byte[] content, byte[] approved) =>
        content.AsSpan().SequenceEqual(approved) || (Of(approved) is { } converted && content.AsSpan().SequenceEqual(converted));

    /// <summary>Whether the content is all converted, and the length that it had before.</summary>
    /// <param name="content">Read from its start to its end.</param>
    public static bool IsConverted(Stream content, out long originalLength)
    {
        var buffer = new byte[81920];
        var (length, lines, afterReturn) = (0L, 0L, false);
        originalLength = 0;
        while (content.Read(buffer) is var count and > 0)
        {
            foreach (var value in buffer.AsSpan(0, count))
            {
                if (value == 0 || afterReturn != (value == '\n')) return false;
                afterReturn = value == '\r';
                if (value == '\n') lines++;
            }

            length += count;
        }

        originalLength = length - lines;
        return lines > 0 && !afterReturn;
    }

    /// <summary>Adds converted content as it was before. Its CRs are only those of the conversion.</summary>
    public static void AppendOriginal(IncrementalHash hash, Stream content)
    {
        var buffer = new byte[81920];
        while (content.Read(buffer) is var count and > 0)
        {
            var kept = 0;
            for (var i = 0; i < count; i++)
            {
                if (buffer[i] != '\r') buffer[kept++] = buffer[i];
            }

            hash.AppendData(buffer, 0, kept);
        }
    }
}
