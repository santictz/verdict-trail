using System.Text;

namespace VerdictTrail.Core;

/// <summary>
/// What a playback prints. Every line says that it is recorded, and every value is written with the rules of the packet, so
/// nothing in a recording can pass for a result of now. See specs/agent-workflow/recorded-session.md.
/// </summary>
public sealed class RecordedText
{
    private const string Label = "RECORDED ";

    private readonly StringBuilder _text = new();

    /// <summary>Adds one line. Only what is written in the code of this tool is not escaped.</summary>
    public RecordedText Line(FormattableString line)
    {
        var values = line.GetArguments().Select(value => (object)Visible(FormattableString.Invariant($"{value}"))).ToArray();
        _text.Append(Label).AppendFormat(System.Globalization.CultureInfo.InvariantCulture, line.Format, values).Append('\n');
        return this;
    }

    /// <summary>Adds the whole text of a file, quoted line by line.</summary>
    public RecordedText Quote(byte[] content)
    {
        foreach (var line in ReviewPacket.SplitLines(content))
        {
            _text.Append(Label).Append("  | ").Append(ReviewPacket.ToVisible(line[^1] == '\n' ? line.AsSpan(..^1) : line)).Append('\n');
        }

        return content.Length == 0 ? Line($"  (empty)") : this;
    }

    /// <summary>The text with every special character written as its number, so it stays on one line.</summary>
    public static string Visible(string text) => ReviewPacket.ToVisible(Encoding.UTF8.GetBytes(text));

    public override string ToString() => _text.ToString();
}
