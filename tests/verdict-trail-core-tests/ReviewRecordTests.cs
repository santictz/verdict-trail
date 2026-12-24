using System.Text;
using System.Text.Json.Nodes;

namespace VerdictTrail.Core.Tests;

/// <summary>Reviews 14 and 15 of specs/agent-workflow/reviews.md.</summary>
public class ReviewRecordTests
{
    private static readonly string Hash = new('b', 64);

    private static readonly ReviewRecord Valid = new(
        "20261224T000000Z-00000000", new string('c', 40), Hash, "Neon (Gemini)", ReviewVerdict.Pass, DateTimeOffset.UnixEpoch, Hash, Hash);

    public static TheoryData<string> Reviewers => ["N", "Ñandú 審査", new string('n', 100), string.Concat(Enumerable.Repeat("😀", 100))];

    public static TheoryData<string> NotReviewers =>
        ["", " ", " \u00A0\u3000", new string('n', 101), "a\nb", "a\rb", "a\tb", "a\0b", "a\u2028b", "a\u2029b", "a\u202Eb", "a\u200Bb", "a\U000E0041b"];

    public static TheoryData<string, ReviewRecord> Impossible => new()
    {
        { "id", Valid with { AttemptId = "../20261224T000000Z-00000000" } },
        { "candidate", Valid with { CandidateRevision = "main" } },
        { "approval", Valid with { ApprovalSha256 = Hash[1..] } },
        { "packet", Valid with { PacketSha256 = Hash.ToUpperInvariant() } },
        { "answer", Valid with { AnswerSha256 = $"{Hash}\n" } },
        { "verdict", Valid with { Verdict = (ReviewVerdict)7 } },
        { "reviewer", Valid with { Reviewer = "a\nb" } },
    };

    [Fact]
    public void ARecordIsReadAsItWasWritten()
    {
        foreach (var record in new[] { Valid, Valid with { Verdict = ReviewVerdict.Fail, Reviewer = "Ñandú 審査" } })
        {
            Assert.Equal(record, Parse(record.ToJson()));
        }

        Assert.Equal("pass", (string?)JsonNode.Parse(Valid.ToJson())!["verdict"]);
        Assert.Equal(1, (int?)JsonNode.Parse(Valid.ToJson())!["schemaVersion"]);
    }

    [Theory]
    [MemberData(nameof(Impossible))]
    public void AnImpossibleRecordIsNotWritten(string reason, ReviewRecord record) =>
        Assert.True(Record.Exception(record.ToJson) is InvalidInputException, reason);

    [Theory]
    [InlineData("attemptId", "\"latest\"")]
    [InlineData("candidateRevision", "\"HEAD\"")]
    [InlineData("approvalSha256", "\"\"")]
    [InlineData("packetSha256", "\"0\"")]
    [InlineData("answerSha256", "null")]
    [InlineData("verdict", "\"risk-accepted\"")]
    [InlineData("verdict", "0")]
    [InlineData("reviewer", "\" \"")]
    [InlineData("reviewer", "\"a\\u2028b\"")]
    [InlineData("schemaVersion", "2")]
    [InlineData("approved", "true")]
    public void AnImpossibleRecordIsNotRead(string property, string value)
    {
        var json = JsonNode.Parse(Valid.ToJson())!;
        json[property] = JsonNode.Parse(value);

        Assert.Throws<InvalidInputException>(() => Parse(json.ToJsonString()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("""{"schemaVersion":1}""")]
    public void SomethingElseIsNotARecord(string json) => Assert.Throws<InvalidInputException>(() => Parse(json));

    [Theory]
    [MemberData(nameof(Reviewers))]
    public void AVisibleNameIsAReviewer(string name) => Assert.True(ReviewRecord.IsReviewer(name));

    [Theory]
    [MemberData(nameof(NotReviewers))]
    public void AnEmptyLongOrHiddenNameIsNot(string name) => Assert.False(ReviewRecord.IsReviewer(name));

    [Fact]
    public void ARecordThatIsNotUtf8IsNotRead()
    {
        var json = Encoding.UTF8.GetBytes(Valid.ToJson());
        json[json.AsSpan().IndexOf("Neon"u8)] = 0xFF;

        Assert.Throws<InvalidInputException>(() => ReviewRecord.Parse(json));
    }

    private static ReviewRecord Parse(string json) => ReviewRecord.Parse(Encoding.UTF8.GetBytes(json));
}
