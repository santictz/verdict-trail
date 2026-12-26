using VerdictTrail.Core;

namespace VerdictTrail.Cli;

/// <summary>How verdicts are written for people, in the console and in reports.</summary>
internal static class StatusText
{
    public static string Of(CriterionStatus status) => status.ToString().ToUpperInvariant();

    public static string Of(TestOutcome outcome) => outcome switch
    {
        TestOutcome.NotExecuted => "not executed",
        TestOutcome.Missing => "missing from the results",
        _ => outcome.ToString().ToLowerInvariant(),
    };

    public static string Of(DifferenceKind kind) => kind switch
    {
        DifferenceKind.Specification => "The specification grew",
        DifferenceKind.NewTest => "Not in the approved run",
        _ => kind.ToString().ToLowerInvariant(),
    };

    public static string Of(DecisionStatus status) =>
        status == DecisionStatus.ReadyForReview ? "READY FOR REVIEW" : "BLOCKED";
}
