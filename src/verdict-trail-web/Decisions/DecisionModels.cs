namespace VerdictTrail.Web.Decisions;

public enum HumanOutcome { Approved, Rejected }

/// <summary>Worked out on each load from the current check. Never stored.</summary>
public enum DecisionStanding { Applies, NoLongerApplies, Superseded }

public sealed record HumanDecision(
    long Id, DateTimeOffset DecidedAtUtc, HumanOutcome Outcome, string Reason,
    DecisionStanding Standing, IReadOnlyList<string> BlockedBy);

/// <summary>Newest first. ApprovalBlockedBy is empty only when approving is possible.</summary>
public sealed record DecisionHistory(
    IReadOnlyList<HumanDecision> Decisions, bool CanApprove, IReadOnlyList<string> ApprovalBlockedBy);

public sealed record DecisionRequest(HumanOutcome Outcome, string Reason);

public abstract record SubmitState
{
    public sealed record Idle : SubmitState;
    public sealed record Saving : SubmitState;
    public sealed record Saved(HumanDecision Decision) : SubmitState;
    public sealed record ReasonRejected(string Message) : SubmitState;
    public sealed record NoLongerReady(IReadOnlyList<string> Reasons) : SubmitState;

    /// <summary>The evidence was read, and no readable file has this key any more.</summary>
    public sealed record EvidenceGone : SubmitState;

    /// <summary>It says nothing new about the evidence: the check could not run, or the row could not be written.</summary>
    public sealed record Failed(string Message) : SubmitState;
}
