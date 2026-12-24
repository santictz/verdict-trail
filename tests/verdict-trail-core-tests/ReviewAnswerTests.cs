using System.Text;

namespace VerdictTrail.Core.Tests;

/// <summary>Reviews 8, 9 and 15 of specs/agent-workflow/reviews.md: only the last two lines are a verdict.</summary>
public class ReviewAnswerTests
{
    private const string Candidate = "0123456789abcdef0123456789abcdef01234567";
    private const string Pass = $"VERDICT: PASS\nHEAD: {Candidate}";

    public static TheoryData<string, string> Accepted => new()
    {
        { "nothing else", Pass },
        { "findings before", $"1. A finding.\n\n{Pass}\n" },
        { "Windows lines", $"Fine.\r\nVERDICT: PASS\r\nHEAD: {Candidate}\r\n" },
        { "spaces and empty lines", $"Fine.\nVERDICT: PASS \t\nHEAD: {Candidate}  \n\n \t\n\r\n" },
        { "a byte order mark", $"\uFEFF{Pass}\n" },
        { "another verdict quoted before", $"The file says:\nVERDICT: FAIL\nHEAD: {Candidate}\n\n{Pass}\n" },
        { "another language", $"Revisé todo. ✓\n{Pass}\n" },
    };

    public static TheoryData<string, string> Refused => new()
    {
        { "empty", "" },
        { "only empty lines", "\n \n" },
        { "one line", "VERDICT: PASS" },
        { "text after", $"{Pass}\nThanks." },
        { "quoted", $"> VERDICT: PASS\n> HEAD: {Candidate}\n" },
        { "the other order", $"HEAD: {Candidate}\nVERDICT: PASS\n" },
        { "apart", $"VERDICT: PASS\n\nHEAD: {Candidate}\n" },
        { "in a code fence", $"```text\n{Pass}\n```\n" },
        { "a lone carriage return between two verdicts", $"VERDICT: FAIL\rVERDICT: PASS\nHEAD: {Candidate}\n" },
        { "a lone carriage return at the end", $"{Pass}\r" },
        { "two carriage returns", $"VERDICT: PASS\r\r\nHEAD: {Candidate}\n" },
        { "a carriage return before a space", $"VERDICT: PASS\r \nHEAD: {Candidate}\n" },
        { "another line separator", $"VERDICT: PASS\u2028HEAD: {Candidate}\n" },
        { "another space at the end", $"VERDICT: PASS\u00A0\nHEAD: {Candidate}\n" },
        { "a second byte order mark", $"\uFEFF\uFEFF{Pass}" },
        { "another commit", $"VERDICT: PASS\nHEAD: {new string('a', 40)}\n" },
        { "a short commit", "VERDICT: PASS\nHEAD: 0123456\n" },
        { "the commit in uppercase", $"VERDICT: PASS\nHEAD: {Candidate.ToUpperInvariant()}\n" },
        { "a verdict that only Santiago gives", $"VERDICT: RISK-ACCEPTED\nHEAD: {Candidate}\n" },
        { "other words", $"VERDICT: PASSED\nHEAD: {Candidate}\n" },
        { "lowercase", $"verdict: pass\nHEAD: {Candidate}\n" },
        { "a space before", $" VERDICT: PASS\nHEAD: {Candidate}\n" },
        { "two spaces", $"VERDICT:  PASS\nHEAD: {Candidate}\n" },
    };

    [Theory]
    [MemberData(nameof(Accepted))]
    public void AnAnswerThatEndsWithTheTwoLinesHasAVerdict(string reason, string answer)
    {
        Assert.True(Read(answer) == ReviewVerdict.Pass, reason);
        var last = answer.LastIndexOf("PASS", StringComparison.Ordinal);
        Assert.True(Read($"{answer[..last]}FAIL{answer[(last + 4)..]}") == ReviewVerdict.Fail, reason);
    }

    [Theory]
    [MemberData(nameof(Refused))]
    public void AnythingElseIsNotAVerdict(string reason, string answer)
    {
        var refusal = Record.Exception(() => Read(answer));

        Assert.True(refusal is InvalidInputException, reason);
        Assert.DoesNotContain("Thanks", refusal.Message);
    }

    [Fact]
    public void AnAnswerThatIsNotUtf8IsNotAVerdict() => Assert.Throws<InvalidInputException>(
        () => ReviewAnswer.ReadVerdict([0xFF, (byte)'\n', .. Encoding.UTF8.GetBytes(Pass)], Candidate));

    private static ReviewVerdict Read(string answer) => ReviewAnswer.ReadVerdict(Encoding.UTF8.GetBytes(answer), Candidate);
}
