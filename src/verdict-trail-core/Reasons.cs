namespace VerdictTrail.Core;

/// <summary>Stable codes that other tools can rely on, shared by more than one policy.</summary>
public static class Reasons
{
    public const string NotBoundToCode = "evidence-not-bound-to-code";
    public const string Stale = "evidence-stale";
    /// <summary>Followed by a colon and the path.</summary>
    public const string ChecksChanged = "checks-changed";
    public const string TamperedOrCorrupt = "evidence-tampered-or-corrupt";
}
