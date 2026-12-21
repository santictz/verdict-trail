using VerdictTrail.Core;
using VerdictTrail.Web.Decisions;

namespace VerdictTrail.Web.Tests;

/// <summary>Synthetic histories for the states table in decisions.md.</summary>
internal static class DecisionExamples
{
    private static readonly DateTimeOffset At = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

    public static readonly HumanDecision Approval =
        new(1, At, HumanOutcome.Approved, "The boundary case is covered.", DecisionStanding.Applies, []);
    public static readonly HumanDecision Rejection =
        new(2, At.AddMinutes(5), HumanOutcome.Rejected, "The assertion ignores <b>time zones</b>.", DecisionStanding.Applies, []);

    public static readonly DecisionHistory Ready = new([], true, []);
    public static readonly DecisionHistory MissingLink = new([], false, ["criterion-unverified:AC-01"]);
    public static readonly DecisionHistory Imported = new([], false, [Reasons.NotBoundToCode]);
    public static readonly DecisionHistory Approved = new([Approval], true, []);
    public static readonly DecisionHistory Rejected = new([Rejection], true, []);
    public static readonly DecisionHistory NoLongerApplies = new(
        [Approval with { Standing = DecisionStanding.NoLongerApplies, BlockedBy = [Reasons.Stale] }],
        false, [Reasons.Stale]);
    public static readonly DecisionHistory Superseded = new(
        [Rejection, Approval with { Standing = DecisionStanding.Superseded }], true, []);
}
