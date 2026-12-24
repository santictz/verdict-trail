using System.Text;

namespace VerdictTrail.Core;

/// <summary>The end of a reviewer's answer. See specs/agent-workflow/reviews.md.</summary>
public static class ReviewAnswer
{
    /// <param name="candidate">The commit that the answer has to name.</param>
    /// <exception cref="InvalidInputException">The last two lines are not a verdict about that commit.</exception>
    public static ReviewVerdict ReadVerdict(ReadOnlySpan<byte> answer, string candidate)
    {
        // Only a line feed ends a line. The rest of what looks like one could hide another verdict.
        var lines = Decode(answer, "The answer").Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            var hasEnd = index < lines.Length - 1;
            lines[index] = (hasEnd && lines[index].EndsWith('\r') ? lines[index][..^1] : lines[index]).TrimEnd(' ', '\t');
        }

        var last = Array.FindLastIndex(lines, line => line.Length > 0);
        if (last < 1 || lines[last] != $"HEAD: {candidate}")
        {
            throw new InvalidInputException("The last line of the answer does not name the commit of this attempt.");
        }

        return lines[last - 1] switch
        {
            "VERDICT: PASS" => ReviewVerdict.Pass,
            "VERDICT: FAIL" => ReviewVerdict.Fail,
            _ => throw new InvalidInputException("The line before the last one of the answer is not a verdict."),
        };
    }

    /// <summary>Without replacing what is not UTF-8, because then two different files would read the same.</summary>
    /// <param name="name">For the error.</param>
    internal static string Decode(ReadOnlySpan<byte> text, string name)
    {
        try
        {
            return AgentScope.StrictUtf8.GetString(text.StartsWith(Encoding.UTF8.Preamble) ? text[3..] : text);
        }
        catch (DecoderFallbackException exception)
        {
            throw new InvalidInputException($"{name} is not UTF-8 text.", exception);
        }
    }
}
