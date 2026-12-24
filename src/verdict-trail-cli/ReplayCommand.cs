using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>
/// Checks the files of a recorded session and shows it. It starts nothing and decides nothing. See
/// specs/agent-workflow/recorded-session.md.
/// </summary>
internal static class ReplayCommand
{
    public static async Task<int> RunAsync(string[] args, Repository repository, TextWriter output)
    {
        var folder = RecordingFolder.Find(repository, new Options(args, "--recording"));
        var recording = await folder.ReadListAsync();
        var files = await folder.ReadFilesAsync(recording);

        string text;
        try
        {
            var session = RecordedSession.Read(recording, files);
            foreach (var evidence in session.Results.Select(result => result.Evidence).OfType<RecordedEvidence>().Distinct())
            {
                RequireFollows(session, evidence);
            }

            text = ReplayPrinter.Print(session);
        }
        catch (InvalidInputException exception)
        {
            // From here on, nothing that is wrong is a mistake in the options.
            throw new ToolException(exception.Message, exception);
        }

        await output.WriteAsync(text);
        return ExitCodes.ReadyForReview;
    }

    /// <summary>Evaluates the recorded report again, which must give the same evidence.</summary>
    private static void RequireFollows(RecordedSession session, RecordedEvidence recorded)
    {
        var inputs = recorded.Evidence.Inputs;
        bool follows;
        try
        {
            follows = EvidenceChecker.FollowsFromItsInputs(
                recorded.Evidence, Read(inputs.CriteriaPath)!, Read(inputs.LinksPath)!, Read(inputs.TrxPath), Read(inputs.ObservationsPath));
        }
        catch (InvalidInputException exception)
        {
            // Its own message can repeat what a file says.
            throw new ToolException($"{recorded.Path}: a file that it names cannot be evaluated.", exception);
        }

        if (!follows)
        {
            throw new ToolException($"{recorded.Path}: it does not follow from its own files.");
        }

        SourceFile? Read(string? path) =>
            path is null ? null : new SourceFile(path, session.ContentOf(RecordedSession.Resolve(recorded.Folder, path)));
    }
}
