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
    /// <summary>The names of the other two files, in the folder of the attempt.</summary>
    public const string PacketName = "review-packet.md";
    public const string AnswerName = "review.md";

    private const int CurrentSchemaVersion = 1;
    private const int MaxReviewerLength = 100;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    [JsonPropertyOrder(-1)]
    public int SchemaVersion => CurrentSchemaVersion;

    /// <summary>Whether it can name a reviewer: up to 100 characters on one line, with something to see.</summary>
    public static bool IsReviewer(string text) =>
        !string.IsNullOrWhiteSpace(text)
        && text.EnumerateRunes().Count() <= MaxReviewerLength
        && !text.EnumerateRunes().Any(AgentScope.IsHidden);

    /// <exception cref="InvalidInputException">The record describes something that cannot happen.</exception>
    public string ToJson()
    {
        Validate();
        return JsonSerializer.Serialize(this, Json);
    }

    /// <exception cref="InvalidInputException">The content is not a record this version can read.</exception>
    public static ReviewRecord Parse(ReadOnlySpan<byte> json)
    {
        var record = StrictJson.DeserializeVersioned<ReviewRecord>(ReviewAnswer.Decode(json, "review: the file"), "review", CurrentSchemaVersion);
        record.Validate();
        return record;
    }

    private void Validate()
    {
        Require(AttemptRecord.IsAttemptId(AttemptId), "the id does not have the form of a run id");
        Require(AgentScope.IsRevision(CandidateRevision), "the candidate is not a full SHA");
        Require(new[] { ApprovalSha256, PacketSha256, AnswerSha256 }.All(AttemptRecord.IsSha256), "a hash is not a SHA-256");
        Require(IsReviewer(Reviewer), "the reviewer has no valid name");
        Require(Enum.IsDefined(Verdict), "the verdict is unknown");
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidInputException($"review: {problem}.");
        }
    }
}
