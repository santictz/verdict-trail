namespace VerdictTrail.Core;

/// <summary>The end of a reviewer's answer. See specs/agent-workflow/reviews.md.</summary>
public static class ReviewAnswer
{
    /// <param name="candidate">The commit that the answer has to name.</param>
    /// <exception cref="InvalidInputException">The last two lines are not a verdict about that commit.</exception>
    public static ReviewVerdict ReadVerdict(ReadOnlySpan<byte> answer, string candidate) => throw new NotImplementedException();
}
