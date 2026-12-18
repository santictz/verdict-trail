using System.Text;

namespace VerdictTrail.Core.Tests;

public class ParameterizedLinkTests
{
    private const string BothCases = """{"name":"N.T.Theory","cases":["N.T.Theory [a]","N.T.Theory [b]"]}""";

    [Fact]
    public void PassesWhenEveryListedCasePassed()
    {
        var (criterion, reasons) = Evaluate(BothCases, ("Theory", "N.T.Theory [a]", "Passed"), ("Theory", "N.T.Theory [b]", "Passed"));

        Assert.Equal(CriterionStatus.Passed, criterion.Status);
        Assert.Equal(["N.T.Theory [a]", "N.T.Theory [b]"], criterion.Tests.Select(test => test.TestId));
        Assert.Empty(reasons);
    }

    [Fact]
    public void FailsWhenAListedCaseFailed() =>
        AssertVerdict(
            Evaluate(BothCases, ("Theory", "N.T.Theory [a]", "Passed"), ("Theory", "N.T.Theory [b]", "Failed")),
            CriterionStatus.Failed,
            "criterion-failed:AC-01");

    [Fact]
    public void IsUnverifiedWhenAListedCaseIsMissing() =>
        AssertVerdict(
            Evaluate(BothCases, ("Theory", "N.T.Theory [a]", "Passed")),
            CriterionStatus.Unverified,
            "criterion-unverified:AC-01");

    [Fact]
    public void IsUnverifiedAndAmbiguousWhenAnUnlistedCaseRan() =>
        AssertVerdict(
            Evaluate(
                BothCases,
                ("Theory", "N.T.Theory [a]", "Passed"),
                ("Theory", "N.T.Theory [b]", "Passed"),
                ("Theory", "a custom display name", "Passed")),
            CriterionStatus.Unverified,
            "criterion-unverified:AC-01",
            "criterion-ambiguous:AC-01");

    [Fact]
    public void DoesNotAcceptACaseThatBelongsToAnotherTest() =>
        AssertVerdict(
            Evaluate(BothCases, ("Theory", "N.T.Theory [a]", "Passed"), ("Other", "N.T.Theory [b]", "Passed")),
            CriterionStatus.Unverified,
            "criterion-unverified:AC-01");

    [Fact]
    public void KeepsPlainNamesWorkingNextToCases()
    {
        var (criterion, _) = Evaluate(
            $"""
            "N.T.Fact",{BothCases}
            """,
            ("Fact", "N.T.Fact", "Passed"),
            ("Theory", "N.T.Theory [a]", "Passed"),
            ("Theory", "N.T.Theory [b]", "Passed"));

        Assert.Equal(CriterionStatus.Passed, criterion.Status);
        Assert.Equal(3, criterion.Tests.Count);
    }

    [Theory]
    [InlineData("""{"name":"N.T.Theory","cases":[]}""", "no cases")]
    [InlineData("""{"name":"N.T.Theory","cases":["a","a"]}""", "repeats case")]
    [InlineData("""{"name":"N.T.Theory","cases":[" "]}""", "blank case")]
    [InlineData("""{"name":"N.T.Theory"}""", "links")]
    [InlineData("""{"name":"N.T.Theory","cases":["a"],"extra":1}""", "links")]
    [InlineData("""{"name":"N.T.Theory","cases":["a"]},"N.T.Theory" """, "repeats test")]
    [InlineData("1", "links")]
    public void RejectsInvalidCaseLists(string tests, string expectedInMessage)
    {
        var exception = Assert.Throws<InvalidInputException>(() => Specify(tests));
        Assert.Contains(expectedInMessage, exception.Message);
    }

    private static void AssertVerdict(
        (CriterionResult Criterion, IReadOnlyList<string> Reasons) actual, CriterionStatus status, params string[] reasons)
    {
        Assert.Equal(status, actual.Criterion.Status);
        Assert.Equal(reasons, actual.Reasons);
    }

    private static (CriterionResult Criterion, IReadOnlyList<string> Reasons) Evaluate(
        string tests, params (string Method, string Name, string Outcome)[] results)
    {
        var report = new StringBuilder("""<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"><Results>""");
        foreach (var (index, result) in results.Index())
        {
            report.Append($"""<UnitTestResult testId="{index}" testName="{result.Name}" outcome="{result.Outcome}" />""");
        }

        report.Append("</Results><TestDefinitions>");
        foreach (var (index, result) in results.Index())
        {
            report.Append($"""<UnitTest id="{index}" name="{result.Name}"><TestMethod className="N.T" name="{result.Method}" /></UnitTest>""");
        }

        report.Append("</TestDefinitions></TestRun>");

        var parsed = TrxReader.Read(new MemoryStream(Encoding.UTF8.GetBytes(report.ToString())));
        var criteria = CriterionEvaluator.Evaluate(Specify(tests), parsed, new Dictionary<string, Observation>());
        var decision = DecisionPolicy.Decide(criteria, parsed.Count, 0, EvidenceSource.Generated);
        return (Assert.Single(criteria), decision.Reasons);
    }

    private static Specification Specify(string tests) => Specification.Parse(
        """{"schemaVersion":1,"specVersion":"1","criteria":[{"id":"AC-01","title":"t","given":"g","when":"w","then":"t"}]}""",
        $$"""{"schemaVersion":1,"specVersion":"1","suite":"s.csproj","links":[{"criterionId":"AC-01","tests":[{{tests}}]}]}""");
}
