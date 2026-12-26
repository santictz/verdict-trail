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

/// <summary>What a person approved, how the working tree differs from it, and the run of the approved tests on the current code.</summary>
/// <param name="SuitePath">The suite of the approved links. The current one is in the execution.</param>
/// <param name="Inputs">The files that were evaluated, kept in the folder of the run.</param>
/// <param name="Criteria">Empty when the code did not compile with the approved tests.</param>
public sealed record ApprovedRun(
    string Revision,
    string ApprovalSha256,
    IReadOnlyList<string> AllowedPaths,
    IReadOnlyList<CheckDifference> Differences,
    string SuitePath,
    EvidenceInputs Inputs,
    bool BuildFailed,
    IReadOnlyList<CriterionResult> Criteria);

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
    private const int WithoutApproval = 2;
    private const int WithApproval = 3;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    [JsonPropertyOrder(-1)]
    public int SchemaVersion => Approved is null ? WithoutApproval : WithApproval;

    /// <summary>Null when the run was not compared with an approved revision. The file has no such field then.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ApprovedRun? Approved { get; init; }

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <exception cref="InvalidInputException">The content is not evidence this version can read.</exception>
    public static Evidence Parse(string json)
    {
        var evidence = StrictJson.DeserializeVersioned<Evidence>(json, "evidence", WithoutApproval, WithApproval);
        var isGenerated = evidence.Source == EvidenceSource.Generated;
        if (isGenerated != evidence.Subject is not null || isGenerated != evidence.Execution is not null)
        {
            throw new InvalidInputException("evidence: only generated evidence has a subject and an execution.");
        }

        // The serializer does not tell a field that is null from one that is not there.
        using var document = JsonDocument.Parse(json);
        var version = document.RootElement.GetProperty("schemaVersion").GetInt32();
        if (version != evidence.SchemaVersion || (version == WithoutApproval && document.RootElement.TryGetProperty("approved", out _)))
        {
            throw new InvalidInputException($"evidence: only schemaVersion {WithApproval} has, and needs, the field approved.");
        }

        if (evidence.Approved is not null)
        {
            ApprovedRunRules.Require(evidence);
        }

        return evidence;
    }

    /// <summary>For the commands that have an approval of their own.</summary>
    /// <exception cref="InvalidInputException">The content is not evidence of a run without an approval.</exception>
    public static Evidence ParseWithoutApproval(string json) =>
        Parse(json) is { Approved: null } evidence
            ? evidence
            : throw new InvalidInputException($"evidence: unsupported schemaVersion {WithApproval}; this command reads {WithoutApproval}.");
}
