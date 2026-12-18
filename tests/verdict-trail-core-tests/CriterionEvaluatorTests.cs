namespace VerdictTrail.Core.Tests;

public class CriterionEvaluatorTests
{
    private static readonly Dictionary<string, Observation> NoObservations = [];

    [Fact]
    public void PassesWhenEveryLinkedTestPassed() =>
        Assert.Equal(
            CriterionStatus.Passed,
            Evaluate(["A", "B"], Result("A", TestOutcome.Passed), Result("B", TestOutcome.Passed)).Status);

    [Fact]
    public void FailsWhenAnyLinkedTestFailed() =>
        Assert.Equal(
            CriterionStatus.Failed,
            Evaluate(["A", "B", "Missing"], Result("A", TestOutcome.Passed), Result("B", TestOutcome.Failed)).Status);

    [Fact]
    public void IsUnverifiedWithoutLinkedTests()
    {
        var criterion = Evaluate([], Result("A", TestOutcome.Passed));

        Assert.Equal(CriterionStatus.Unverified, criterion.Status);
        Assert.Empty(criterion.Tests);
    }

    [Fact]
    public void IsUnverifiedWhenALinkedTestIsMissingFromTheResults()
    {
        var criterion = Evaluate(["A", "B"], Result("A", TestOutcome.Passed));

        Assert.Equal(CriterionStatus.Unverified, criterion.Status);
        Assert.Equal(TestOutcome.Missing, criterion.Tests[1].Outcome);
    }

    [Fact]
    public void IsUnverifiedWhenALinkedTestWasSkipped() =>
        Assert.Equal(
            CriterionStatus.Unverified,
            Evaluate(["A", "B"], Result("A", TestOutcome.Passed), Result("B", TestOutcome.NotExecuted)).Status);

    [Fact]
    public void FailsWhenResultsForTheSameTestDisagree() =>
        Assert.Equal(
            CriterionStatus.Failed,
            Evaluate(["A"], Result("A", TestOutcome.Passed), Result("A", TestOutcome.Failed)).Status);

    [Fact]
    public void MatchesTestNamesExactly() =>
        Assert.Equal(CriterionStatus.Unverified, Evaluate(["N.Test"], Result("n.test", TestOutcome.Passed)).Status);

    [Fact]
    public void AttachesMessageAndObservationToTheLinkedTest()
    {
        var observations = new Dictionary<string, Observation> { ["A"] = new("A", "201", "409") };

        var criterion = CriterionEvaluator.Evaluate(
            Specify(["A"]), [new TestResult("A", TestOutcome.Failed, "boom")], observations)[0];

        Assert.Equal(new LinkedTest("A", TestOutcome.Failed, "boom", "201", "409"), Assert.Single(criterion.Tests));
    }

    private static TestResult Result(string testId, TestOutcome outcome) => new(testId, outcome);

    private static CriterionResult Evaluate(string[] tests, params TestResult[] results) =>
        Assert.Single(CriterionEvaluator.Evaluate(Specify(tests), results, NoObservations));

    private static Specification Specify(string[] tests)
    {
        var names = string.Join(",", tests.Select(test => $"\"{test}\""));
        var links = tests.Length == 0 ? "" : $$"""{"criterionId":"AC-01","tests":[{{names}}]}""";
        return Specification.Parse(
            """{"schemaVersion":1,"specVersion":"1","criteria":[{"id":"AC-01","title":"t","given":"g","when":"w","then":"t"}]}""",
            $$"""{"schemaVersion":1,"specVersion":"1","suite":"s.csproj","links":[{{links}}]}""");
    }
}
