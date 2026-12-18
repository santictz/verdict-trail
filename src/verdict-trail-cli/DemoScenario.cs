using VerdictTrail.Core;

namespace VerdictTrail.Cli;

/// <summary>A demo scenario and the exact verdict it must produce. Every criterion but AC-01 must pass.</summary>
internal sealed record DemoScenario(
    string Title,
    CriterionStatus AdjacentBooking,
    DecisionStatus Decision,
    params string[] Reasons)
{
    private const string AdjacentBookingId = "AC-01";

    public static readonly DemoScenario Faulty = new(
        "The implementation has a boundary defect",
        CriterionStatus.Failed,
        DecisionStatus.Blocked,
        "criterion-failed:AC-01",
        "test-process-exit-code:2");

    public static readonly DemoScenario Fixed = new(
        "The implementation is correct",
        CriterionStatus.Passed,
        DecisionStatus.ReadyForReview);

    public static readonly DemoScenario MissingLink = new(
        "Every test passes, but no test is linked to AC-01",
        CriterionStatus.Unverified,
        DecisionStatus.Blocked,
        "criterion-unverified:AC-01");

    public bool Matches(Evidence evidence) =>
        evidence.Criteria.Any(criterion => criterion.CriterionId == AdjacentBookingId)
        && evidence.Criteria.All(criterion => criterion.Status
            == (criterion.CriterionId == AdjacentBookingId ? AdjacentBooking : CriterionStatus.Passed))
        && evidence.Decision.Status == Decision
        && evidence.Decision.Reasons.Order().SequenceEqual(Reasons.Order());
}
