using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Runs;

/// <summary>Turns a failure to read the repository into a sentence that is safe to show.</summary>
/// <remarks>
/// The sentence never carries an exception message, Git's own output, an absolute path or the home folder.
/// Only a failure kind and a repository-relative subject chosen by Workspace reach the screen.
/// </remarks>
public static class LoadFailure
{
    public const string General = "Cannot check the repository. Check Git and repository access, then retry.";

    public static string Describe(Exception error) => error switch
    {
        ToolException { Failure: ToolFailure.GitUnavailable } =>
            "Git is not available. Install Git or fix PATH, then retry.",
        ToolException { Failure: ToolFailure.GitFailed, Subject: { } query } =>
            $"Git could not read the repository: {Safe(query)}. Run it in the repository to see why, then retry.",
        ToolException { Failure: ToolFailure.GitTimedOut, Subject: { } query } =>
            $"{Safe(query)} did not answer in time. Retry, or check the repository for problems.",
        ToolException { Failure: ToolFailure.NoCommits } =>
            "The repository has no commits. Make a first commit, then retry.",
        ToolException { Failure: ToolFailure.NestedCheckout, Subject: { } folder } =>
            $"A Git worktree or clone inside the repository blocks the check: {Safe(folder)}. "
            + "Move it outside the repository or list it in .gitignore, then retry.",
        ToolException { Failure: ToolFailure.Submodule, Subject: { } folder } =>
            $"{Safe(folder)} is a submodule, and submodules are not supported. Remove it, then retry.",
        ToolException { Failure: ToolFailure.NotUtf8, Subject: { } path } =>
            $"The name of {Whole(path)}, or the target of that link, is not valid UTF-8. "
            + "Rename or replace it, and stage the change if Git follows it, then retry.",
        InvalidInputException =>
            "A path in the repository was refused for safety, such as a symbolic link that leaves it. Fix it, then retry.",
        ToolException { Failure: ToolFailure.NoAccess } or IOException or UnauthorizedAccessException =>
            "Files in the repository cannot be read. Check access permissions, then retry.",
        _ => General,
    };

    // Escapes control characters and keeps the length bounded.
    private static string Safe(string subject) => RunReader.Excerpt(subject, "");

    /// <summary>
    /// The byte to correct can be the last one. Linux opens paths of up to 4,096 bytes, and Workspace escapes one with 6 characters at most.
    /// </summary>
    internal const int LongestPath = 4096 * 6;

    private static string Whole(string path) => path.Length <= LongestPath ? path : Safe(path);
}
