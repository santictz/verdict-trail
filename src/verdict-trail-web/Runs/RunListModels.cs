namespace VerdictTrail.Web.Runs;

public enum VerdictFilter { All, Blocked, Ready }

/// <summary>Page starts at 1. Kept for one visit and never put in the URL.</summary>
public sealed record RunQuery(
    VerdictFilter Verdict = VerdictFilter.All, string? Reason = null, string Search = "", int Page = 1);

/// <summary>Text to recognize a run. Links, focus and decisions always use the full key.</summary>
/// <param name="KeyPrefix">Null unless two files would look the same.</param>
public sealed record RunLabel(string Title, string? KeyPrefix);

public sealed record RunCause(string Code, string Text);

/// <param name="Primary">Null when the run is ready, or blocked without a reason.</param>
public sealed record RunRow(RunSummary Run, RunLabel Label, RunCause? Primary, int MoreCauses);

/// <summary>All, Blocked and Ready count the whole snapshot. Matches counts what the filters leave.</summary>
/// <param name="ReasonOptions">Every current reason in the snapshot, and the chosen one even if no run has it any more.</param>
public sealed record RunListPage(
    IReadOnlyList<RunRow> Rows, int Matches, int Page, int PageCount,
    int All, int Blocked, int Ready,
    IReadOnlyList<RunCause> ReasonOptions, IReadOnlyList<UnreadableRun> Unreadable);

/// <summary>A new instance asks for focus once. A null key means the list heading.</summary>
public sealed class ListFocus(string? key)
{
    public string? Key { get; } = key;
}

/// <summary>The sections of a run that a URL fragment can name.</summary>
public enum RunAnchor { HumanDecision, Criteria }
