using System.Text.Json;
using System.Text.Json.Serialization;

namespace VerdictTrail.Core;

public enum ReviewVerdict
{
    [JsonStringEnumMemberName("pass")]
    Pass,

    [JsonStringEnumMemberName("fail")]
    Fail,
}

/// <summary>What an independent reviewer answered about one attempt. See specs/agent-workflow/reviews.md.</summary>
/// <param name="Reviewer">Stated by the person who saved the answer. Nobody checks it.</param>
public sealed record ReviewRecord(
    string AttemptId,
    string CandidateRevision,
    string ApprovalSha256,
    string Reviewer,
    ReviewVerdict Verdict,
    DateTimeOffset RecordedAtUtc,
    string PacketSha256,
    string AnswerSha256)
{
    private const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    [JsonPropertyOrder(-1)]
    public int SchemaVersion => CurrentSchemaVersion;

    /// <summary>Whether it can name a reviewer: up to 100 characters on one line, with something to see.</summary>
    public static bool IsReviewer(string text) => throw new NotImplementedException();

    /// <exception cref="InvalidInputException">The record describes something that cannot happen.</exception>
    public string ToJson() => throw new NotImplementedException();

    /// <exception cref="InvalidInputException">The content is not a record this version can read.</exception>
    public static ReviewRecord Parse(string json) => throw new NotImplementedException();
}
