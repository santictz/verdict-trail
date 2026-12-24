using System.Text.Json;
using System.Text.Json.Serialization;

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
public sealed record AttemptRecord(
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
        Validate();
        return record;
    }

    private static void Validate()
    {
    }
}
