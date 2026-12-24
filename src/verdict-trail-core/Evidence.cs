using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerdictTrail.Core;

/// <summary>The code a generated run was executed against.</summary>
/// <param name="TreeSha256">Identifies the content of every file, committed or not.</param>
public sealed record EvidenceSubject(string Commit, bool WorkingTreeDirty, string TreeSha256, string Variant)
{
    /// <summary>The variant when no demo fault was active.</summary>
    public const string RealCode = "production";
}

/// <summary>How a generated run was executed.</summary>
/// <param name="SuiteAssemblySha256">Null when the run ended before the suite was built.</param>
public sealed record EvidenceExecution(
    DateTimeOffset StartedAtUtc,
    DateTimeOffset FinishedAtUtc,
    string SdkVersion,
    string ToolVersion,
    string SuitePath,
    string? SuiteAssemblySha256);

public sealed record EvidenceInputs(
    string SpecVersion,
    string CriteriaPath,
    string CriteriaSha256,
    string LinksPath,
    string LinksSha256,
    string? TrxPath,
    string? TrxSha256,
    string? ObservationsPath,
    string? ObservationsSha256,
    int? TestExitCode);

public sealed record Evidence(
    string RunId,
    DateTimeOffset CreatedAtUtc,
    EvidenceSource Source,
    EvidenceSubject? Subject,
    EvidenceExecution? Execution,
    EvidenceInputs Inputs,
    IReadOnlyList<CriterionResult> Criteria,
    Decision Decision)
{
    private const int CurrentSchemaVersion = 2;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    [JsonPropertyOrder(-1)]
    public int SchemaVersion => CurrentSchemaVersion;

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <exception cref="InvalidInputException">The content is not evidence this version can read.</exception>
    public static Evidence Parse(string json)
    {
        var evidence = StrictJson.DeserializeVersioned<Evidence>(json, "evidence", CurrentSchemaVersion);
        var isGenerated = evidence.Source == EvidenceSource.Generated;
        return isGenerated == evidence.Subject is not null && isGenerated == evidence.Execution is not null
            ? evidence
            : throw new InvalidInputException("evidence: only generated evidence has a subject and an execution.");
    }
}
