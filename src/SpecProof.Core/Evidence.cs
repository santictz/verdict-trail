using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpecProof.Core;

/// <summary>The code a generated run was executed against.</summary>
public sealed record EvidenceSubject(string Commit, bool WorkingTreeDirty, string? DiffSha256, string Variant);

public sealed record EvidenceInputs(
    string SpecVersion,
    string CriteriaSha256,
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
    EvidenceInputs Inputs,
    IReadOnlyList<CriterionResult> Criteria,
    Decision Decision)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    [JsonPropertyOrder(-1)]
    public int SchemaVersion => 1;

    public string ToJson() => JsonSerializer.Serialize(this, Json);
}
