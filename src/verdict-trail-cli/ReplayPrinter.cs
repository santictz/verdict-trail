using VerdictTrail.Core;

namespace VerdictTrail.Cli;

/// <summary>Writes a recorded session. The results come from its records, and what nobody can check says so.</summary>
internal static class ReplayPrinter
{
    public static string Print(RecordedSession session)
    {
        var text = new RecordedText();
        PrintHeader(session.Recording, text);
        foreach (var (index, result) in session.Results.Index())
        {
            PrintEvent(session, index + 1, result, text);
        }

        text.Line($"End of the recording")
            .Line($"  Checked again: every file has its listed hash, the records agree with each other, and each evidence")
            .Line($"  follows from its own criteria, links and test report.")
            .Line($"  Not checked: the commits, the packet, the logs, whether an evidence was stale, the notes, and what the")
            .Line($"  recording says about who took part, the protections and the other sessions.")
            .Line($"  Nothing ran now, this says nothing about the code of this checkout, and a person still has to decide.");
        return text.ToString();
    }

    private static void PrintHeader(Recording recording, RecordedText text)
    {
        text.Line($"{recording.Title}")
            .Line($"  This is a recording of {recording.RecordedOn}. Nothing of it runs now.")
            .Line($"  Implementer: {recording.Implementer}")
            .Line($"  Reviewer:    {recording.Reviewer}")
            .Line($"  Other sessions that were started: {recording.OtherSessions.Count}");
        foreach (var other in recording.OtherSessions) text.Line($"    - {other}");
        text.Line($"  What prevented the agent from writing, as a person states it:")
            .Line($"    - To the judge: {recording.Protections.Judge}")
            .Line($"    - To the approval: {recording.Protections.Approval}")
            .Line($"    - To the attempts: {recording.Protections.Attempts}")
            .Line($"    - To the settings of the hook: {recording.Protections.HookSettings}")
            .Line($"  What limited the reviewer: {recording.Protections.Reviewer}")
            .Line($"  Left out of the recording:");
        foreach (var part in recording.LeftOut) text.Line($"    - {part}");
        text.Line($"");
    }

    private static void PrintEvent(RecordedSession session, int number, RecordedResult result, RecordedText text)
    {
        var kind = result.Event switch
        {
            VerifyEvent => "verify",
            AttemptEvent => "attempt",
            ReviewEvent => "review",
            CheckEvent => "check",
            _ => "note",
        };
        text.Line($"Event {number} of {session.Results.Count}: {kind}");
        if (result.Event.IsDemonstration) text.Line($"  DEMONSTRATION, caused by a person. The agent did not do this.");
        switch (result.Event)
        {
            case NoteEvent note:
                text.Line($"  {note.Title}")
                    .Line($"  Written by the {note.By.ToString().ToLowerInvariant()}, not checked:")
                    .Quote(session.ContentOf(note.Source));
                break;
            case AttemptEvent attempt:
                PrintAttempt(attempt, result, session, text);
                break;
            case ReviewEvent review:
                text.Line($"  Attempt:   {result.Review!.AttemptId}")
                    .Line($"  Reviewer:  {result.Review.Reviewer}")
                    .Line($"  Verdict:   {result.Review.Verdict.ToString().ToUpperInvariant()}. It is not an approval")
                    .Line($"  Packet:    {review.Source.Replace("review.json", ReviewRecord.PacketName)}")
                    .Line($"  Answer:")
                    .Quote(session.ContentOf(review.Source.Replace("review.json", ReviewRecord.AnswerName)));
                break;
            case CheckEvent check:
                text.Line($"  Evidence:  {check.Source}")
                    .Line($"  Exit code: {check.ExitCode}")
                    .Line($"  Output, printed by the command, not checked again:")
                    .Quote(session.ContentOf(check.Output));
                break;
            default:
                PrintEvidence(result.Evidence!, session, text);
                break;
        }

        text.Line($"");
    }

    private static void PrintAttempt(AttemptEvent item, RecordedResult result, RecordedSession session, RecordedText text)
    {
        var attempt = result.Attempt!;
        text.Line($"  Attempt:   {attempt.AttemptId}")
            .Line($"  Started by: {(item.StartedBy == AttemptStarter.StopHook ? "stop-hook" : "command")}, as a person states it")
            .Line($"  Candidate: {attempt.CandidateRevision}")
            .Line($"  Steps:");
        foreach (var step in attempt.Steps)
        {
            var end = step.Result == AttemptStepResult.TimedOut ? "timed out" : step.Result.ToString().ToLowerInvariant();
            text.Line($"    - {step.Name}: {end}{(step.ExitCode is { } code ? $", exit code {code}" : "")}{(step.Log is { } log ? $", {log.Path}" : "")}");
        }

        if (result.Evidence is { } evidence) PrintEvidence(evidence, session, text);
        var outcome = attempt.Outcome switch
        {
            AttemptOutcome.ReadyForReview => "READY FOR REVIEW",
            AttemptOutcome.Blocked => "BLOCKED",
            AttemptOutcome.NeedsPerson => "NEEDS A PERSON",
            AttemptOutcome.Stopped => "STOPPED",
            _ => "INCOMPLETE",
        };
        text.Line($"  Outcome:   {outcome}");
        foreach (var reason in attempt.Reasons) text.Line($"    - {reason}");
        if (result.CorrectionsLeft is { } left) text.Line($"  Corrections left: {left}");
    }

    private static void PrintEvidence(RecordedEvidence recorded, RecordedSession session, RecordedText text)
    {
        var evidence = recorded.Evidence;
        var titles = Specification.ReadCriteria(
                new Workspace.SourceFile("", session.ContentOf(RecordedSession.Resolve(recorded.Folder, evidence.Inputs.CriteriaPath))).Text)
            .ToDictionary(criterion => criterion.Id, criterion => criterion.Title);
        text.Line($"  Evidence:  {recorded.Path}")
            .Line($"  Commit:    {evidence.Subject!.Commit}");
        foreach (var criterion in evidence.Criteria)
        {
            text.Line($"  {criterion.CriterionId}  {StatusText.Of(criterion.Status)}  {titles[criterion.CriterionId]}");
            if (criterion.Tests.Count == 0) text.Line($"         no linked test");
            foreach (var name in criterion.UnlistedCases) text.Line($"         {name}: not listed in the links");
            foreach (var test in criterion.Tests.Where(test => test.Outcome != TestOutcome.Passed))
            {
                text.Line($"         {test.TestId}: {StatusText.Of(test.Outcome)}");
                if (test is { Expected: not null, Observed: not null })
                {
                    text.Line($"         expected {test.Expected}, observed {test.Observed}");
                }
            }
        }

        text.Line($"  Decision:  {StatusText.Of(evidence.Decision.Status)}");
        foreach (var reason in evidence.Decision.Reasons) text.Line($"    - {reason}");
    }
}
