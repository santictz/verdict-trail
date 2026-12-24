namespace VerdictTrail.Core;

/// <summary>
/// How many attempts an approval still gives: one, and two corrections. See specs/agent-workflow/corrections.md.
/// </summary>
public sealed class CorrectionLimit
{
    private const int Corrections = 2;

    private readonly AttemptRecord[] _records;
    private readonly string _approvalSha256;

    /// <param name="records">Those of any approval, in any order.</param>
    public CorrectionLimit(IEnumerable<AttemptRecord> records, string approvalSha256)
    {
        _records = [.. records.Where(record => record.ApprovalSha256 == approvalSha256)];
        _approvalSha256 = approvalSha256;
    }

    /// <summary>After the first verdict, this is also how many corrections are left.</summary>
    public int AttemptsLeft => Math.Max(0, 1 + Corrections - _records.Count(record => IsVerdict(record.Outcome)));

    /// <summary>Whether the outcome says something about the work. The others do not use an attempt.</summary>
    public static bool IsVerdict(AttemptOutcome outcome) => outcome is AttemptOutcome.Blocked or AttemptOutcome.ReadyForReview;

    public CorrectionLimit With(AttemptRecord record) => new([.. _records, record], _approvalSha256);

    /// <summary>The most recent attempt of this candidate that does not have to be repeated, or null.</summary>
    public AttemptRecord? FindExamined(string candidate) => _records
        .Where(record => record.CandidateRevision == candidate
            && (IsVerdict(record.Outcome) || record.Outcome == AttemptOutcome.NeedsPerson))
        .MaxBy(record => record.StartedAtUtc);
}
