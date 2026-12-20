namespace VerdictTrail.Workspace;

/// <summary>The tool itself could not do its job, so there is no verdict about the code.</summary>
/// <param name="failure">The cause, when it is one a host can explain on its own.</param>
/// <param name="subject">
/// What the cause is about, safe to show: a repository-relative folder, or a Git subcommand with its exit code.
/// Never an absolute path or Git's own output.
/// </param>
public sealed class ToolException(
    string message, Exception? innerException = null, ToolFailure failure = ToolFailure.Other, string? subject = null)
    : Exception(message, innerException)
{
    public ToolFailure Failure { get; } = failure;

    public string? Subject { get; } = subject;
}
