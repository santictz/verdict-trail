namespace VerdictTrail.Core;

/// <summary>Stable codes that other tools can rely on, shared by more than one policy.</summary>
public static class Reasons
{
    public const string NotBoundToCode = "evidence-not-bound-to-code";
    public const string Stale = "evidence-stale";
    /// <summary>Followed by a colon and the path.</summary>
    public const string ChecksChanged = "checks-changed";
    /// <summary>Followed by a colon and a reason of the run with the approved tests.</summary>
    public const string ApprovedChecks = "approved-checks";
    public const string BuildFailed = "build-failed";
    public const string SharedChecksFailed = "shared-checks-failed";
    /// <summary>Followed by a colon and the step.</summary>
    public const string AttemptStopped = "attempt-stopped";
    public const string ToolTimeout = "tool-timeout";
    public const string TamperedOrCorrupt = "evidence-tampered-or-corrupt";
}
