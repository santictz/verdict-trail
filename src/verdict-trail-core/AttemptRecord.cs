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
    private const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    [JsonPropertyOrder(-1)]
    public int SchemaVersion => CurrentSchemaVersion;

    /// <exception cref="InvalidInputException">The record describes something that cannot happen.</exception>
    public string ToJson()
    {
        Validate();
        return JsonSerializer.Serialize(this, Json);
    }

    /// <exception cref="InvalidInputException">The content is not a record this version can read.</exception>
    public static AttemptRecord Parse(string json)
    {
        var record = StrictJson.DeserializeVersioned<AttemptRecord>(json, "attempt", CurrentSchemaVersion);
        record.Validate();
        return record;
    }

    private void Validate()
    {
        Require(new[] { ApprovedRevision, CandidateRevision, ToolRevision }.All(AgentScope.IsRevision), "a revision is not a full SHA");
        Require(Steps.All(step => step is not null) && Reasons.All(reason => !string.IsNullOrWhiteSpace(reason)), "an entry is empty");
        Require(
            new[] { ApprovalSha256, BundleSha256, CriteriaSha256, LinksSha256 }
                .Concat(Steps.Select(step => step.Log).Append(Evidence).OfType<AttemptFile>().Select(file => file.Sha256))
                .All(Sha256().IsMatch),
            "a hash is not a SHA-256");

        // Only the shared checks can be left out before the last step.
        var names = Steps.Select(step => step.Name).ToArray();
        var expected = AttemptSteps.InOrder.Where(name => name != AttemptSteps.SharedChecks || names.Contains(name))
            .Where(name => name != AttemptSteps.Verify || names.Contains(name) || !names.Contains(AttemptSteps.Recheck));
        Require(names.SequenceEqual(expected.Take(names.Length)), "the steps are not in order");
        Require((Outcome == AttemptOutcome.Incomplete) == FinishedAtUtc is null, "only an incomplete attempt has no end");
        Require(
            Evidence is null || Outcome == AttemptOutcome.Incomplete || names.Contains(AttemptSteps.Verify),
            "there is evidence without a verification");
        Require(FollowsFromItsSteps(), "the outcome does not follow from the steps");
    }

    private bool FollowsFromItsSteps()
    {
        var last = Steps.LastOrDefault();
        var failed = Steps.Where(step => step.Result != AttemptStepResult.Passed).ToArray();
        return Outcome switch
        {
            AttemptOutcome.Incomplete => Reasons.Count == 0,
            AttemptOutcome.ReadyForReview => Reasons.Count == 0 && Evidence is not null
                && failed.Length == 0 && Steps.Count == AttemptSteps.InOrder.Count,
            AttemptOutcome.NeedsPerson => Reasons.Count > 0
                && Reasons.All(reason => reason.StartsWith($"{Core.Reasons.ChecksChanged}:", StringComparison.Ordinal))
                && Steps is [{ Name: AttemptSteps.Compare, Result: AttemptStepResult.Failed }],
            AttemptOutcome.Blocked => last is { Name: AttemptSteps.Recheck, Result: AttemptStepResult.Passed }
                && failed is [{ Result: AttemptStepResult.Failed } step]
                && (step.Name == AttemptSteps.Build
                    ? Evidence is null && Reasons is [Core.Reasons.BuildFailed]
                    : step.Name == AttemptSteps.Verify && Evidence is not null && Reasons.Count > 0),
            // With an exit code, the shared checks ran and failed. Without one, they could not start or finish.
            AttemptOutcome.Stopped => last is not null && last.Result != AttemptStepResult.Passed
                && Reasons is [var reason]
                && reason == (last is { Name: AttemptSteps.SharedChecks, Result: AttemptStepResult.Failed, ExitCode: not null }
                    ? Core.Reasons.SharedChecksFailed
                    : $"{Core.Reasons.AttemptStopped}:{last.Name}"),
            _ => false,
        };
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidInputException($"attempt: {problem}.");
        }
    }

    [GeneratedRegex(@"\A[0-9a-f]{64}\z")]
    private static partial Regex Sha256();
}
