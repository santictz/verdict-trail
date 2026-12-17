using SpecProof.Core;

namespace SpecProof.Cli;

/// <summary>A demo scenario and the exact verdict it must produce.</summary>
internal sealed record DemoScenario(
    string Title,
    CriterionStatus AdjacentBooking,
    CriterionStatus Overlap,
    DecisionStatus Decision,
    params string[] Reasons)
{
    public static readonly DemoScenario Faulty = new(
        "The implementation has a boundary defect",
        CriterionStatus.Failed,
        CriterionStatus.Passed,
        DecisionStatus.Blocked,
        "criterion-failed:AC-01",
        "test-process-exit-code:2");

    public static readonly DemoScenario Fixed = new(
        "The implementation is correct",
        CriterionStatus.Passed,
        CriterionStatus.Passed,
        DecisionStatus.ReadyForReview);

    public static readonly DemoScenario MissingLink = new(
        "Every test passes, but no test is linked to AC-01",
        CriterionStatus.Unverified,
        CriterionStatus.Passed,
        DecisionStatus.Blocked,
        "criterion-unverified:AC-01");

    public bool Matches(Evidence evidence) =>
        evidence.Criteria.Select(criterion => (criterion.CriterionId, criterion.Status))
            .SequenceEqual([("AC-01", AdjacentBooking), ("AC-02", Overlap)])
        && evidence.Decision.Status == Decision
        && evidence.Decision.Reasons.Order().SequenceEqual(Reasons.Order());
}
