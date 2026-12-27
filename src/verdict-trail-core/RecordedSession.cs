using System.Security.Cryptography;

namespace VerdictTrail.Core;

/// <summary>An evidence of the recording, and the folder that its paths start from.</summary>
/// <param name="Folder">Empty or ending with a slash.</param>
public sealed record RecordedEvidence(string Path, string Folder, Evidence Evidence);

/// <summary>What the records say about one event. Only what its kind has is there.</summary>
/// <param name="CorrectionsLeft">Only after an attempt with a verdict.</param>
public sealed record RecordedResult(
    RecordedEvent Event,
    RecordedEvidence? Evidence = null,
    AttemptRecord? Attempt = null,
    int? CorrectionsLeft = null,
    ReviewRecord? Review = null);

/// <summary>
/// A recording whose files agree with each other. It does not evaluate the evidence again, because reading a test report is
/// not its work: who uses it has to. See specs/agent-workflow/recorded-session.md.
/// </summary>
public sealed class RecordedSession
{
    private const string ApprovalName = "approval.json";
    private const string RunsFolder = "artifacts/runs/";

    private readonly IReadOnlyDictionary<string, byte[]> _files;
    private readonly HashSet<string> _used = [ApprovalName];
    private readonly HashSet<(string Source, bool IsCheck)> _shown = [];
    private readonly Dictionary<string, AttemptRecord> _attempts = [];
    private readonly Dictionary<string, RecordedEvidence> _verified = [];
    private readonly Dictionary<string, CorrectionLimit> _limits = [];
    private readonly AgentScope.ApprovalFile _approval;
    private readonly string _approvalSha256;

    private RecordedSession(Recording recording, IReadOnlyDictionary<string, byte[]> files)
    {
        Recording = recording;
        _files = files;
        foreach (var file in recording.Files)
        {
            Require(Hash(file.Path) == file.Sha256, file.Path, "it is not the file of the list");
        }

        _approval = Parse(ApprovalName, AgentScope.ReadApproval);
        _approvalSha256 = Hash(ApprovalName);

        var results = new List<RecordedResult>();
        var last = DateTimeOffset.MinValue;
        var isAfterTheSession = false;
        foreach (var item in recording.Events)
        {
            isAfterTheSession |= item.IsDemonstration;
            Require(
                !isAfterTheSession || item.IsDemonstration || item is NoteEvent { By: NoteAuthor.Person },
                item.Source, "it comes after a demonstration, where only a person can add notes");
            Require(
                item is NoteEvent || _shown.Add((item.Source, item is CheckEvent)), item.Source, "it is the source of two events");
            _used.Add(item.Source);
            var result = item switch
            {
                VerifyEvent => ReadVerify(item),
                AttemptEvent => ReadAttempt(item),
                ReviewEvent => ReadReview(item),
                CheckEvent check => ReadCheck(check),
                _ => new RecordedResult(item),
            };
            if (TimeOf(result) is { } time)
            {
                Require(time >= last, item.Source, "it is earlier than the event before it");
                last = time;
            }

            results.Add(result);
        }

        Results = results;
        foreach (var file in recording.Files)
        {
            Require(_used.Contains(file.Path), file.Path, "no event or record uses it");
        }
    }

    public Recording Recording { get; }

    /// <summary>One for each event, in order.</summary>
    public IReadOnlyList<RecordedResult> Results { get; }

    /// <param name="files">The content of every listed file, by its path.</param>
    /// <exception cref="InvalidInputException">Two of them do not agree. The message never repeats their content.</exception>
    public static RecordedSession Read(Recording recording, IReadOnlyDictionary<string, byte[]> files) => new(recording, files);

    public byte[] ContentOf(string path) => _files[path];

    /// <summary>The path in the recording of a file that a record names, whichever way a person wrote it.</summary>
    /// <param name="folder">Where the paths of that record start.</param>
    public static string Resolve(string folder, string path) =>
        folder + string.Join('/', path.Replace('\\', '/').Split('/').Where(name => name is not ("" or ".")));

    private static DateTimeOffset? TimeOf(RecordedResult result) => result switch
    {
        { Event: VerifyEvent } => result.Evidence!.Evidence.Execution!.StartedAtUtc,
        { Attempt: { } attempt } => attempt.StartedAtUtc,
        { Review: { } review } => review.RecordedAtUtc,
        _ => null,
    };

    private RecordedResult ReadVerify(RecordedEvent item)
    {
        var evidence = ReadEvidence(item.Source);
        _verified.Add(item.Source, evidence);
        return new RecordedResult(item, evidence);
    }

    private RecordedResult ReadCheck(CheckEvent check)
    {
        _used.Add(check.Output);
        Require(_verified.TryGetValue(check.Source, out var evidence), check.Source, "its check comes before its verify");
        Require(
            check.ExitCode == 1 || evidence!.Evidence.Decision.Status == DecisionStatus.ReadyForReview,
            check.Source, "its check cannot give 0, because it is blocked");
        return new RecordedResult(check, evidence);
    }

    private RecordedEvidence ReadEvidence(string path)
    {
        var evidence = Parse(path, Evidence.ParseWithoutApproval);
        var start = path.LastIndexOf(RunsFolder, StringComparison.Ordinal);
        Require(path == $"{path[..start]}{RunsFolder}{evidence.RunId}/evidence.json", path, "its folder belongs to another run");
        Require(
            evidence is
            {
                Source: EvidenceSource.Generated,
                Subject: { WorkingTreeDirty: false, Variant: EvidenceSubject.RealCode },
            },
            path, "it is not about the real code of one commit");

        var recorded = new RecordedEvidence(path, path[..start], evidence);
        var inputs = evidence.Inputs;
        UseNamed(recorded.Folder, inputs.CriteriaPath, inputs.CriteriaSha256);
        UseNamed(recorded.Folder, inputs.LinksPath, inputs.LinksSha256);
        if (inputs.TrxPath is not null) UseNamed(recorded.Folder, inputs.TrxPath, inputs.TrxSha256);
        if (inputs.ObservationsPath is not null) UseNamed(recorded.Folder, inputs.ObservationsPath, inputs.ObservationsSha256);
        return recorded;
    }

    private RecordedResult ReadAttempt(RecordedEvent item)
    {
        var attempt = Parse(item.Source, AttemptRecord.Parse);
        if (attempt.SchemaVersion != 1)
        {
            throw new InvalidInputException("A recorded session requires a version 1 attempt.");
        }

        var folder = FolderOf(item.Source);
        Require(folder.EndsWith($"/{attempt.AttemptId}/", StringComparison.Ordinal) || folder == $"{attempt.AttemptId}/",
            item.Source, "its folder belongs to another attempt");
        Require(
            attempt.ApprovalSha256 == _approvalSha256
                && attempt.ApprovedRevision == _approval.ApprovedRevision
                && attempt.AllowedPaths.SequenceEqual(_approval.AllowedPaths),
            item.Source, "it belongs to another approval");
        foreach (var log in attempt.Steps.Select(step => step.Log).OfType<AttemptFile>())
        {
            UseNamed(folder, log.Path, log.Sha256);
        }

        var evidence = attempt.Evidence is null ? null : ReadEvidenceOf(attempt, folder);
        var attempts = folder[..^$"{attempt.AttemptId}/".Length];
        var limit = _limits.GetValueOrDefault(attempts) ?? new CorrectionLimit([], _approvalSha256);
        Require(limit.AttemptsLeft > 0, item.Source, "it starts when no corrections are left");
        _limits[attempts] = limit = limit.With(attempt);
        _attempts.Add(folder, attempt);
        return new RecordedResult(
            item, evidence, attempt, CorrectionLimit.IsVerdict(attempt.Outcome) ? limit.AttemptsLeft : null);
    }

    private RecordedEvidence ReadEvidenceOf(AttemptRecord attempt, string folder)
    {
        var path = Resolve(folder, attempt.Evidence!.Path);
        UseNamed(folder, attempt.Evidence.Path, attempt.Evidence.Sha256);
        var recorded = ReadEvidence(path);
        var evidence = recorded.Evidence;
        var inputs = evidence.Inputs;
        var suite = attempt.Steps.Single(step => step.Name == AttemptSteps.Verify);
        Require(
            evidence.Subject!.Commit == attempt.CandidateRevision
                && inputs.CriteriaPath == attempt.CriteriaPath && inputs.CriteriaSha256 == attempt.CriteriaSha256
                && inputs.LinksPath == attempt.LinksPath && inputs.LinksSha256 == attempt.LinksSha256
                && inputs.TestExitCode == suite.ExitCode,
            path, "it is not the evidence of its attempt");

        Require(
            (suite.Result == AttemptStepResult.TimedOut) == evidence.Decision.Reasons.Contains(Reasons.ToolTimeout),
            path, "its decision and the step of its attempt do not agree about the time limit");
        Require(
            (suite.Result == AttemptStepResult.Passed) == (evidence.Decision.Status == DecisionStatus.ReadyForReview),
            path, "its decision is not the one of its attempt");
        Require(
            attempt.Outcome != AttemptOutcome.Blocked || attempt.Reasons.SequenceEqual(evidence.Decision.Reasons),
            path, "its reasons are not those of its attempt");
        return recorded;
    }

    private RecordedResult ReadReview(RecordedEvent item)
    {
        var review = Parse(item.Source, json => ReviewRecord.Parse(System.Text.Encoding.UTF8.GetBytes(json)));
        var folder = FolderOf(item.Source);
        Require(
            _attempts.TryGetValue(folder, out var attempt) && attempt.Outcome == AttemptOutcome.ReadyForReview,
            item.Source, "there is no ready attempt before it in its folder");
        Require(
            review.AttemptId == attempt!.AttemptId
                && review.CandidateRevision == attempt.CandidateRevision
                && review.ApprovalSha256 == attempt.ApprovalSha256,
            item.Source, "it is about another attempt");
        UseNamed(folder, ReviewRecord.PacketName, review.PacketSha256);
        UseNamed(folder, ReviewRecord.AnswerName, review.AnswerSha256);
        ReviewVerdict verdict;
        try
        {
            verdict = ReviewAnswer.ReadVerdict(_files[folder + ReviewRecord.AnswerName], attempt.CandidateRevision);
        }
        catch (InvalidInputException exception)
        {
            throw Problem(item.Source, "its answer has no verdict about its candidate", exception);
        }

        Require(verdict == review.Verdict, item.Source, "its answer has another verdict");
        return new RecordedResult(item, Review: review);
    }

    private static string FolderOf(string path) => path[..(path.LastIndexOf('/') + 1)];

    /// <summary>Requires the file that a record names, with the hash that it says.</summary>
    private void UseNamed(string folder, string name, string? sha256)
    {
        // Resolve would drop the first slash, and no other command accepts such a path.
        Require(!RootedPath.Is(name), folder, "a path in a record starts at the root");
        var path = Resolve(folder, name);
        // The name comes from a record, so the message does not repeat it when it is not a file of the list.
        Require(_files.ContainsKey(path), folder, "a file that a record names is not in the list");
        Require(Hash(path) == sha256, path, "it is not the one that its record names");
        _used.Add(path);
    }

    private string Hash(string path) => _files.TryGetValue(path, out var content)
        ? Convert.ToHexStringLower(SHA256.HashData(content))
        : throw Problem(path, "it is not in the recording");

    private T Parse<T>(string path, Func<string, T> parse)
    {
        Require(_files.ContainsKey(path), path, "it is not in the recording");
        try
        {
            return parse(ReviewAnswer.Decode(_files[path], path));
        }
        catch (InvalidInputException exception)
        {
            // Its own message can repeat what the file says.
            throw Problem(path, "it is not a file that this version can read", exception);
        }
    }

    private static void Require(bool condition, string path, string problem)
    {
        if (!condition)
        {
            throw Problem(path, problem);
        }
    }

    private static InvalidInputException Problem(string path, string problem, Exception? cause = null) =>
        cause is null ? new($"{path}: {problem}.") : new($"{path}: {problem}.", cause);
}
