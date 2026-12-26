using System.Buffers;
using System.Globalization;
using System.Text;

namespace VerdictTrail.Core;

/// <summary>
/// Paths come from the agent. Escaped, they stay on one line and two of them never print the same text.
/// </summary>
public static class PrintedPath
{
    /// <summary>The order of the bytes that Git gives, which is not that of the escaped text.</summary>
    public static IComparer<byte[]> ByBytes { get; } =
        Comparer<byte[]>.Create((left, right) => left.AsSpan().SequenceCompareTo(right));

    public static string Of(ReadOnlySpan<byte> path)
    {
        var text = new StringBuilder();
        while (!path.IsEmpty)
        {
            var isValid = Rune.DecodeFromUtf8(path, out var rune, out var length) == OperationStatus.Done;
            if (!isValid)
            {
                foreach (var value in path[..length]) text.Append(CultureInfo.InvariantCulture, $"\\x{value:x2}");
            }
            else if (rune.Value == '\\')
            {
                text.Append(@"\\");
            }
            else if (NeedsEscape(rune))
            {
                foreach (var unit in rune.ToString()) text.Append(CultureInfo.InvariantCulture, $"\\u{(int)unit:x4}");
            }
            else
            {
                text.Append(rune);
            }

            path = path[length..];
        }

        return text.ToString();
    }

    /// <returns>The bytes of the path, or null when <see cref="Of"/> never prints that text.</returns>
    public static byte[]? Read(string printed)
    {
        var bytes = new List<byte>();
        var text = new StringBuilder();
        try
        {
            for (var index = 0; index < printed.Length; index++)
            {
                if (printed[index] != '\\')
                {
                    text.Append(printed[index]);
                    continue;
                }

                var kind = printed.ElementAtOrDefault(++index);
                if (kind == '\\')
                {
                    text.Append('\\');
                    continue;
                }

                var length = kind switch { 'u' => 4, 'x' => 2, _ => 0 };
                if (length == 0
                    || index + length >= printed.Length
                    || !int.TryParse(printed.AsSpan(index + 1, length), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
                {
                    return null;
                }

                index += length;
                if (kind == 'u')
                {
                    text.Append((char)value);
                    continue;
                }

                Flush();
                bytes.Add((byte)value);
            }

            Flush();
        }
        catch (EncoderFallbackException)
        {
            return null;
        }

        // Whatever was read in another way than the one it is printed in does not give the same text.
        var path = bytes.ToArray();
        return Of(path) == printed ? path : null;

        void Flush()
        {
            bytes.AddRange(AgentScope.StrictUtf8.GetBytes(text.ToString()));
            text.Clear();
        }
    }

    internal static bool NeedsEscape(Rune rune) => rune.Value == '\\' || AgentScope.IsHidden(rune);
}
