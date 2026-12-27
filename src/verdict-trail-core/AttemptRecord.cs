using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace VerdictTrail.Core;

public enum AttemptOutcome
{
    /// <summary>Still running, or interrupted.</summary>
    [JsonStringEnumMemberName("incomplete")]
    Incomplete,

    [JsonStringEnumMemberName("ready-for-review")]
    ReadyForReview,

    /// <summary>The agent may correct it.</summary>
    [JsonStringEnumMemberName("blocked")]
    Blocked,

    /// <summary>It could not be completed, so it says nothing about the candidate.</summary>
    [JsonStringEnumMemberName("stopped")]
    Stopped,

    /// <summary>The candidate changes something outside the approved scope.</summary>
    [JsonStringEnumMemberName("needs-person")]
    NeedsPerson,
}

public enum AttemptStepResult
{
    [JsonStringEnumMemberName("passed")]
    Passed,

    [JsonStringEnumMemberName("failed")]
    Failed,

    [JsonStringEnumMemberName("timed-out")]
    TimedOut,
}

/// <summary>The steps of an attempt, in the order they run. Their names are part of the record and of the reasons.</summary>
public static class AttemptSteps
{
    public const string Compare = "compare";
    public const string Checkout = "checkout";
    public const string Restore = "restore";
    public const string Build = "build";
    public const string Verify = "verify";
    public const string SharedChecks = "shared-checks";
    public const string Recheck = "recheck";

    public static IReadOnlyList<string> InOrder { get; } = [Compare, Checkout, Restore, Build, Verify, SharedChecks, Recheck];
}

/// <param name="Path">Relative to the folder of the attempt.</param>
public sealed record AttemptFile(string Path, string Sha256);

/// <param name="ExitCode">Null when the step is not a single command, or its command did not finish.</param>
public sealed record AttemptStep(string Name, AttemptStepResult Result, int? ExitCode, AttemptFile? Log);

/// <summary>What was examined, what judged it and how it ended. See specs/agent-workflow/attempts.md.</summary>
public sealed partial record AttemptRecord(
    string AttemptId,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? FinishedAtUtc,
    string ApprovedRevision,
    string CandidateRevision,
    IReadOnlyList<string> AllowedPaths,
    string ApprovalSha256,
    string BundleSha256,
    string CriteriaPath,
    string CriteriaSha256,
    string LinksPath,
    string LinksSha256,
    string GitVersion,
    string SdkVersion,
    string ToolRevision,
    AttemptOutcome Outcome,
    IReadOnlyList<string> Reasons,
    IReadOnlyList<AttemptStep> Steps,
    AttemptFile? Evidence)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ApprovedToolRevision { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SharedChecksPath { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SharedChecksSha256 { get; init; }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    [JsonPropertyOrder(-1)]
    public int SchemaVersion { get; init; } = 1;

    /// <exception cref="InvalidInputException">The record describes something that cannot happen.</exception>
    public string ToJson()
    {
        Validate();
        return JsonSerializer.Serialize(this, Json);
    }

    /// <summary>Whether a folder with this name belongs to an attempt.</summary>
    public static bool IsAttemptId(string name) => AttemptIds().IsMatch(name);

    /// <summary>A SHA-256 as this tool writes it, in lowercase.</summary>
    internal static bool IsSha256(string text) => Sha256().IsMatch(text);

    /// <exception cref="InvalidInputException">The content is not a record this version can read.</exception>
    public static AttemptRecord Parse(string json)
    {
        var record = StrictJson.DeserializeVersioned<AttemptRecord>(json, "attempt", 1, 2);
        if (record.SchemaVersion == 1)
        {
            using var document = JsonDocument.Parse(json);
            foreach (var field in new[] { "approvedToolRevision", "sharedChecksPath", "sharedChecksSha256" })
            {
                Require(!document.RootElement.TryGetProperty(field, out _), $"unexpected field '{field}' in v1");
            }
        }
        record.Validate();
        return record;
    }

    private void Validate()
    {
        Require(IsAttemptId(AttemptId), "the id does not have the form of a run id");
        Require(new[] { ApprovedRevision, CandidateRevision }.All(AgentScope.IsRevision), "a revision is not a full SHA");
        AgentScope.RequireFolders(AllowedPaths, "attempt");
        if (SchemaVersion == 1)
        {
            Require(ApprovedToolRevision is null && SharedChecksPath is null && SharedChecksSha256 is null,
                "unexpected portable fields in v1");
            Require(ToolRevision == ApprovedRevision, "the verifier is not the approved one");
        }
        else
        {
            Require(SchemaVersion == 2 && AgentScope.IsRevision(ToolRevision) && ToolRevision == ApprovedToolRevision,
                "the verifier does not match the approved tool revision");
            Require(SharedChecksSha256 is not null && IsSha256(SharedChecksSha256), "invalid shared checks hash");
            Require(SharedChecksPath is not null && IsOutOfReach(SharedChecksPath)
                && new[] { CriteriaPath, LinksPath, SharedChecksPath }.All(AgentScope.IsPortablePath),
                "invalid portable input path");
        }
        Require(
            Steps.All(step => step is not null)
                && Reasons.Concat([CriteriaPath, LinksPath, GitVersion, SdkVersion]).All(text => !string.IsNullOrWhiteSpace(text)),
            "an entry is empty");
        Require(new[] { CriteriaPath, LinksPath }.All(IsOutOfReach), "the criteria or the links are not where a person put them");
        Require(
            new[] { ApprovalSha256, BundleSha256, CriteriaSha256, LinksSha256 }
                .Concat(Steps.Select(step => step.Log).Append(Evidence).OfType<AttemptFile>().Select(file => file.Sha256))
                .All(IsSha256),
            "a hash is not a SHA-256");
        Require((Outcome == AttemptOutcome.Incomplete) == FinishedAtUtc is null, "only an incomplete attempt has no end");
        Require(Steps.All(step => Enum.IsDefined(step.Result)), "a step has an unknown result");
        Require(Steps.All(HasItsShape), "a step has an exit code or a log that it cannot have");
        Require(AreInOrder(), "the steps are not in order");
        Require(HasItsEvidence(), "the evidence does not follow from the steps");
        Require(FollowsFromItsSteps(), "the outcome does not follow from the steps");
    }

    // A file inside the repository and not under an allowed path, as steps 1 and 2 require. Written as the person did, with either
    // slash. Ignoring case, as some systems do.
    private bool IsOutOfReach(string path)
    {
        var names = path.Replace('\\', '/').Split('/');
        var plain = string.Join('/', names.Where(name => name is not ("" or ".")));
        return !RootedPath.Is(path)
            && names[^1] is not ("" or ".")
            && !names.Contains("..")
            && !AllowedPaths.Any(allowed => $"{plain}/".StartsWith(allowed, StringComparison.OrdinalIgnoreCase));
    }

    // A command that ran has a log, and an exit code unless it ran out of time. One that could not start has neither.
    private static bool HasItsShape(AttemptStep step)
    {
        if (step.Name is AttemptSteps.Compare or AttemptSteps.Checkout or AttemptSteps.Recheck)
        {
            return step is { Result: not AttemptStepResult.TimedOut, ExitCode: null, Log: null };
        }

        var isItsLog = step.Log is { } log && step.Name switch
        {
            AttemptSteps.Restore => log.Path == "restore.log",
            AttemptSteps.Build => log.Path == "build.log",
            AttemptSteps.SharedChecks => log.Path == "checks.log",
            AttemptSteps.Verify => SuiteLog().IsMatch(log.Path),
            _ => false,
        };
        return step.Result switch
        {
            AttemptStepResult.Passed => isItsLog && step.ExitCode == 0,
            AttemptStepResult.TimedOut => isItsLog && step.ExitCode is null,
            // A suite can end with 0 and still fail, when its report is missing or does not cover the criteria.
            _ => step.ExitCode is null
                ? step.Log is null
                : isItsLog && (step.ExitCode != 0 || step.Name == AttemptSteps.Verify),
        };
    }

    // Every step needs the ones before it. The last one also follows a build or a suite that failed.
    private bool AreInOrder()
    {
        var isRechecked = Steps.LastOrDefault()?.Name == AttemptSteps.Recheck;
        var before = Steps.Take(Steps.Count - 1).ToArray();
        var names = AttemptSteps.InOrder.Take(isRechecked ? before.Length : Steps.Count);
        return (isRechecked ? before : Steps).Select(step => step.Name).SequenceEqual(names)
            && (before.All(step => step.Result == AttemptStepResult.Passed)
                ? !isRechecked || before.Length == AttemptSteps.InOrder.Count - 1
                : isRechecked
                    && before[..^1].All(step => step.Result == AttemptStepResult.Passed)
                    && before[^1] is
                        { Name: AttemptSteps.Build or AttemptSteps.Verify, Result: AttemptStepResult.Failed, ExitCode: not null });
    }

    private bool HasItsEvidence()
    {
        var verify = Steps.FirstOrDefault(step => step.Name == AttemptSteps.Verify);
        if (Evidence is null)
        {
            // Without evidence nothing follows the suite.
            return verify is null || (verify == Steps[^1] && verify.Result != AttemptStepResult.Passed);
        }

        return verify?.Log is { } log
            && Evidence.Path == $"{log.Path[..log.Path.LastIndexOf('/')]}/evidence.json"
            && (verify.Result != AttemptStepResult.Failed || verify != Steps[^1]);
    }

    private bool FollowsFromItsSteps()
    {
        var last = Steps.LastOrDefault();
        return Outcome switch
        {
            AttemptOutcome.Incomplete => Steps.Count == 0 && Reasons.Count == 0,
            AttemptOutcome.ReadyForReview => Reasons.Count == 0
                && Steps.Count == AttemptSteps.InOrder.Count && Steps.All(step => step.Result == AttemptStepResult.Passed),
            AttemptOutcome.NeedsPerson => Reasons.Count > 0 && Reasons.All(NamesAChange)
                && Steps is [{ Name: AttemptSteps.Compare, Result: AttemptStepResult.Failed }],
            AttemptOutcome.Blocked => last is { Name: AttemptSteps.Recheck, Result: AttemptStepResult.Passed }
                && Steps[^2] is { Result: AttemptStepResult.Failed } step
                && (step.Name == AttemptSteps.Build
                    ? Reasons is [Core.Reasons.BuildFailed]
                    : Reasons.Count > 0 && !Reasons.Any(IsOfTheAttempt)),
            // With an exit code, the shared checks ran and failed. Without one, they could not start or finish.
            AttemptOutcome.Stopped => last is not null && last.Result != AttemptStepResult.Passed
                && last is not { Name: AttemptSteps.Build, ExitCode: not null }
                && Reasons is [var reason]
                && reason == (last is { Name: AttemptSteps.SharedChecks, ExitCode: not null }
                    ? Core.Reasons.SharedChecksFailed
                    : $"{Core.Reasons.AttemptStopped}:{last.Name}"),
            _ => false,
        };
    }

    private static bool NamesAChange(string reason) =>
        reason.StartsWith($"{Core.Reasons.ChecksChanged}:", StringComparison.Ordinal)
        && reason.Length > Core.Reasons.ChecksChanged.Length + 1;

    // The evidence never gives the first ones. It gives the last one, but then the attempt stops.
    private static bool IsOfTheAttempt(string reason) => reason.Split(':')[0]
        is Core.Reasons.BuildFailed or Core.Reasons.SharedChecksFailed or Core.Reasons.AttemptStopped or Core.Reasons.ChecksChanged
        or Core.Reasons.ToolTimeout;

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidInputException($"attempt: {problem}.");
        }
    }

    [GeneratedRegex(@"\A[0-9a-f]{64}\z")]
    private static partial Regex Sha256();

    [GeneratedRegex(@"\A[0-9]{8}T[0-9]{6}Z-[0-9a-f]{8}\z")]
    private static partial Regex AttemptIds();

    [GeneratedRegex(@"\Acheckout/artifacts/runs/[0-9]{8}T[0-9]{6}Z-[0-9a-f]{8}/test-output\.log\z")]
    private static partial Regex SuiteLog();
}
