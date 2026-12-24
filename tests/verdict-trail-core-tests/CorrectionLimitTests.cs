namespace VerdictTrail.Core.Tests;

/// <summary>Corrections 17 of specs/agent-workflow/corrections.md: the limit needs no files and no processes.</summary>
public class CorrectionLimitTests
{
    private const string Approval = "approval";

    [Theory]
    [InlineData(3)]
    [InlineData(3, AttemptOutcome.Incomplete, AttemptOutcome.Stopped, AttemptOutcome.NeedsPerson)]
    [InlineData(2, AttemptOutcome.Blocked)]
    [InlineData(1, AttemptOutcome.ReadyForReview, AttemptOutcome.Stopped, AttemptOutcome.Blocked)]
    [InlineData(0, AttemptOutcome.Blocked, AttemptOutcome.Blocked, AttemptOutcome.ReadyForReview)]
    [InlineData(0, AttemptOutcome.Blocked, AttemptOutcome.Blocked, AttemptOutcome.Blocked, AttemptOutcome.Blocked)]
    public void OnlyVerdictsUseAnAttempt(int left, params AttemptOutcome[] outcomes)
    {
        AttemptRecord[] records = [.. outcomes.Select(outcome => Record(outcome))];

        Assert.Equal(left, new CorrectionLimit(records, Approval).AttemptsLeft);
        Assert.Equal(left, records.Aggregate(new CorrectionLimit([], Approval), (limit, record) => limit.With(record)).AttemptsLeft);
        Assert.Equal(3, new CorrectionLimit(records, "other").AttemptsLeft);
    }

    [Fact]
    public void TheMostRecentResultOfACandidateIsFound()
    {
        var limit = new CorrectionLimit(
        [
            Record(AttemptOutcome.Blocked, minute: 2), Record(AttemptOutcome.NeedsPerson, minute: 3),
            Record(AttemptOutcome.ReadyForReview, minute: 1), Record(AttemptOutcome.Stopped, minute: 4),
        ], Approval);

        Assert.Equal(AttemptOutcome.NeedsPerson, limit.FindExamined("candidate")?.Outcome);
        Assert.Null(limit.FindExamined("other"));
    }

    private static AttemptRecord Record(AttemptOutcome outcome, int minute = 0) => new(
        "id", DateTimeOffset.UnixEpoch.AddMinutes(minute), null, "approved", "candidate", [], Approval, "bundle", "criteria",
        "criteria", "links", "links", "git", "sdk", "tool", outcome, [], [], null);
}
