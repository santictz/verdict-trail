using System.Text;

namespace VerdictTrail.Core.Tests;

public class TrxReaderTests
{
    private const string Adjacent = "Reservations.Api.Tests.ReservationAcceptanceTests.AdjacentBookingIsAccepted";
    private const string Overlap = "Reservations.Api.Tests.ReservationAcceptanceTests.OverlapIsRejected";

    [Fact]
    public void ReadsOutcomesAndErrorMessage()
    {
        var results = ReadFixture("faulty.trx");

        Assert.Equal([Adjacent, Overlap], results.Take(2).Select(result => result.TestId));
        Assert.Equal([TestOutcome.Failed, TestOutcome.Passed], results.Take(2).Select(result => result.Outcome));
        Assert.StartsWith("Assert.Equal() Failure", results[0].Message);
        Assert.DoesNotContain("synthetic", results[0].Message);
        Assert.Null(results[1].Message);
    }

    [Fact]
    public void ReadsSkippedTestAsNotExecuted() =>
        Assert.Equal(TestOutcome.NotExecuted, ReadFixture("skipped.trx")[0].Outcome);

    [Fact]
    public void ReadsRunWithoutTests() => Assert.Empty(ReadFixture("empty.trx"));

    [Theory]
    [InlineData("Error", TestOutcome.Failed)]
    [InlineData("Timeout", TestOutcome.Failed)]
    [InlineData("Aborted", TestOutcome.Failed)]
    [InlineData("Inconclusive", TestOutcome.NotExecuted)]
    [InlineData("SomethingNew", TestOutcome.NotExecuted)]
    public void NeverReadsAnUnexpectedOutcomeAsPassed(string outcome, TestOutcome expected) =>
        Assert.Equal(expected, Read(Report($"""<UnitTestResult testName="N.T.A" outcome="{outcome}" />"""))[0].Outcome);

    [Fact]
    public void CapsTheMessageAt500Characters()
    {
        var message = Read(Report(Failure(new string('x', 600))))[0].Message!;

        Assert.Equal(500, message.Length);
    }

    [Fact]
    public void EscapesControlCharactersButKeepsLineBreaks() =>
        Assert.Equal("a\nb\\u009B31m", Read(Report(Failure("a\nb&#x9B;31m")))[0].Message);

    [Fact]
    public void RejectsDocumentTypeDeclarations() =>
        Assert.Throws<InvalidInputException>(() => ReadFixture("doctype.trx"));

    [Theory]
    [InlineData("")]
    [InlineData("<TestRun")]
    [InlineData("<Other />")]
    public void RejectsContentThatIsNotATrxReport(string content) =>
        Assert.Throws<InvalidInputException>(() => Read(content));

    [Theory]
    [InlineData("""<UnitTestResult outcome="Passed" />""")]
    [InlineData("""<UnitTestResult testName="N.T.A" />""")]
    public void RejectsResultWithoutNameOrOutcome(string result) =>
        Assert.Throws<InvalidInputException>(() => Read(Report(result)));

    private static string Failure(string message) =>
        $"""<UnitTestResult testName="N.T.A" outcome="Failed"><Output><ErrorInfo><Message>{message}</Message></ErrorInfo></Output></UnitTestResult>""";

    private static string Report(string results) =>
        $"""<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"><Results>{results}</Results></TestRun>""";

    private static IReadOnlyList<TestResult> Read(string content) =>
        TrxReader.Read(new MemoryStream(Encoding.UTF8.GetBytes(content)));

    private static IReadOnlyList<TestResult> ReadFixture(string name)
    {
        using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "fixtures", name));
        return TrxReader.Read(stream);
    }
}
