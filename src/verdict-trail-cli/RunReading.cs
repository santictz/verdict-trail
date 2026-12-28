using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

internal static class RunReading
{
    /// <summary>For a file that a run uses. Without it, the result could be about something else.</summary>
    /// <param name="name">Relative, because the message shows it.</param>
    /// <returns>Null when there was no file.</returns>
    /// <exception cref="ToolException">It was there, and it went away before it was read.</exception>
    public static T? OrStop<T>(this ReadResult<T> read, string name) where T : class =>
        read.WentAway ? throw CodeChange.Of([name]) : read.OrDeleted();
}
