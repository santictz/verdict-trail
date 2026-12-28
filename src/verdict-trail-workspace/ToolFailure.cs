namespace VerdictTrail.Workspace;

/// <summary>Why the tool could not read the repository, so a host can explain it without Git's own output.</summary>
public enum ToolFailure
{
    Other,
    GitUnavailable,
    GitFailed,
    GitTimedOut,
    NoCommits,
    NestedCheckout,
    Submodule,

    /// <summary>The code was not the same during the whole run. The message names what changed, safe to print.</summary>
    CodeChanged,
}
