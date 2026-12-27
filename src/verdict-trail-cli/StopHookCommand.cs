using System.Text;
using System.Text.Json;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>
/// Answers the Stop hook of Claude Code: verifies what the agent handed in, and makes it continue only when it may
/// correct it. Anything else lets it stop, because stopping approves nothing. See specs/agent-workflow/corrections.md.
/// </summary>
internal static class StopHookCommand
{
    private const string NoCorrectionsLeft = "This approval has no corrections left, so a person continues.";

    /// <returns>Always 0. To Claude Code, 2 means that the agent has to continue.</returns>
    public static async Task<int> RunAsync(
        string[] args, string workingDirectory, TextReader input, TextWriter output, AttemptTools tools)
    {
        Answer answer;
        try
        {
            RequireStopEvent(await input.ReadToEndAsync());
            answer = await VerifyAsync(args, Repository.Find(workingDirectory), tools);
        }
        catch (Exception exception) when (exception is InvalidInputException or ToolException)
        {
            answer = Answer.ToPerson($"Nothing was verified. {exception.Message}");
        }
        catch (Exception exception)
        {
            // Without an answer, nobody would know that nothing was verified.
            answer = Answer.ToPerson($"The verification failed: {exception.GetType().Name}. Nothing is approved.");
        }

        await output.WriteLineAsync(answer.ToJson());
        return 0;
    }

    private static async Task<Answer> VerifyAsync(string[] args, Repository judge, AttemptTools tools)
    {
        var options = new Options(args, "--criteria", "--links", "--approval", "--bundle", "--attempts");
        var git = new GitRunner(tools.Git);
        var original = RealPath.OfPathOutside(judge, options, "--bundle");
        var approval = await Approval.ReadAsync(options, judge, git);
        var setup = AttemptSetup.Read(judge, approval.Scope, options, tools);
        if (!Path.Exists(original))
        {
            return Answer.ToPerson("The agent stopped, but no bundle was handed in, so nothing was verified.");
        }

        using var bundle = await HandedInBundle.CopyAsync(original, tools.CopyTimeout);
        var candidate = await bundle.ReadCandidateAsync(git);
        var limit = new CorrectionLimit(await AttemptsFolder.ReadRecordsAsync(setup.Folder, approval.Sha256), approval.Sha256);
        if (limit.FindExamined(candidate) is { } earlier)
        {
            return Answer.ToPerson(
                $"The agent handed in nothing new, so nothing was verified now. Attempt {earlier.AttemptId} of the same commit: "
                + $"{ToText(earlier.Outcome)}. Record: {Path.Combine(setup.Folder, earlier.AttemptId, Attempt.RecordName)}");
        }

        if (limit.AttemptsLeft == 0)
        {
            return Answer.ToPerson($"{NoCorrectionsLeft} The last candidate was not verified. Attempts: {setup.Folder}");
        }

        var work = new ApprovedWork(approval.Scope, approval.Sha256, bundle.File, candidate);
        var attempt = await Attempt.StartAsync(setup.Folder, judge, work, setup.Files, git, tools);
        var record = await attempt.RunAsync();
        limit = limit.With(record);

        var recordPath = attempt.PathOf(Attempt.RecordName);
        if (record.Outcome != AttemptOutcome.Blocked)
        {
            return Answer.ToPerson($"Attempt {record.AttemptId}: {ToText(record.Outcome)}. Record: {recordPath}");
        }

        return limit.AttemptsLeft == 0
            ? Answer.ToPerson(
                $"Attempt {record.AttemptId}: blocked. {NoCorrectionsLeft}\n{ToList(record.Reasons)}Record: {recordPath}")
            : Answer.ToAgent($"""
                The verification blocked your work. Attempt {record.AttemptId}, commit {record.CandidateRevision}.
                {ToList(record.Reasons)}Log: {attempt.FailedLog}
                Corrections left: {limit.AttemptsLeft}
                To hand in a correction, commit it, run `git bundle create "{original}" HEAD` in your checkout and finish.
                """);
    }

    // Other versions can add fields, so only this one is read.
    private static void RequireStopEvent(string input)
    {
        try
        {
            using var document = JsonDocument.Parse(input);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("hook_event_name", out var name)
                && name.ValueKind == JsonValueKind.String
                && name.ValueEquals("Stop"))
            {
                return;
            }
        }
        catch (JsonException)
        {
            // Its message can repeat the input.
        }

        throw new InvalidInputException("The input is not that of a Stop hook.");
    }

    private static string ToList(IEnumerable<string> reasons)
    {
        var list = new StringBuilder();
        foreach (var reason in reasons) list.Append("- ").Append(SummaryPrinter.Clean(reason)).Append('\n');
        return list.ToString();
    }

    private static string ToText(AttemptOutcome outcome) => outcome switch
    {
        AttemptOutcome.ReadyForReview => "ready for review",
        AttemptOutcome.Blocked => "blocked",
        AttemptOutcome.NeedsPerson => "needs a person, because the candidate changes something outside the approved scope",
        _ => "stopped, so it says nothing about the candidate and a person has to look at it",
    };

    private sealed record Answer(string Text, bool Continues)
    {
        public static Answer ToAgent(string reason) => new(reason, Continues: true);

        public static Answer ToPerson(string message) => new($"VerdictTrail: {message}", Continues: false);

        public string ToJson() => JsonSerializer.Serialize(Continues
            ? new Dictionary<string, string> { ["decision"] = "block", ["reason"] = Text }
            : new Dictionary<string, string> { ["systemMessage"] = Text });
    }
}
