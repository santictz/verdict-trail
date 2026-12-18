using VerdictTrail.Core;

namespace VerdictTrail.Cli;

/// <summary>How verdicts are written for people, in the console and in reports.</summary>
internal static class StatusText
{
    public static string Of(CriterionStatus status) => status.ToString().ToUpperInvariant();

    public static string Of(DecisionStatus status) =>
        status == DecisionStatus.ReadyForReview ? "READY FOR REVIEW" : "BLOCKED";
}
