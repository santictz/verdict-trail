namespace SpecProof.Core;

public enum CriterionStatus
{
    Passed,
    Failed,
    Unverified,
}

public sealed record LinkedTest(
    string TestId, TestOutcome Outcome, string? Message = null, string? Expected = null, string? Observed = null);

public sealed record CriterionResult(string CriterionId, CriterionStatus Status, IReadOnlyList<LinkedTest> Tests);

public static class CriterionEvaluator
{
    public static IReadOnlyList<CriterionResult> Evaluate(
        Specification specification,
        IReadOnlyList<TestResult> results,
        IReadOnlyDictionary<string, Observation> observations)
    {
        var resultsByTest = results.ToLookup(result => result.TestId);

        return [.. specification.Criteria.Select(criterion =>
        {
            LinkedTest[] tests = [.. specification.TestsFor(criterion.Id).SelectMany(Resolve)];
            return new CriterionResult(criterion.Id, ToStatus(tests), tests);
        })];

        IEnumerable<LinkedTest> Resolve(string testId)
        {
            var observation = observations.GetValueOrDefault(testId);
            return resultsByTest[testId]
                .DefaultIfEmpty(new TestResult(testId, TestOutcome.Missing))
                .Select(result => new LinkedTest(
                    testId, result.Outcome, result.Message, observation?.Expected, observation?.Observed));
        }
    }

    private static CriterionStatus ToStatus(LinkedTest[] tests)
    {
        if (tests.Any(test => test.Outcome == TestOutcome.Failed))
        {
            return CriterionStatus.Failed;
        }

        // All() is true for an empty list: a criterion nobody tested must not pass.
        return tests.Length > 0 && tests.All(test => test.Outcome == TestOutcome.Passed)
            ? CriterionStatus.Passed
            : CriterionStatus.Unverified;
    }
}
