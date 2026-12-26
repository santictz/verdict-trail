using System.Text.Json.Serialization;

namespace VerdictTrail.Core;

public enum CriterionStatus
{
    Passed,
    Failed,
    Unverified,
}

public sealed record LinkedTest(
    string TestId, TestOutcome Outcome, string? Message = null, string? Expected = null, string? Observed = null);

public sealed record CriterionResult(string CriterionId, CriterionStatus Status, IReadOnlyList<LinkedTest> Tests)
{
    /// <summary>Cases of a linked theory that ran but are not in the links file, so nobody reviewed them.</summary>
    [JsonRequired]
    public IReadOnlyList<string> UnlistedCases { get; init; } = [];
}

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
            var links = specification.TestsFor(criterion.Id);
            LinkedTest[] tests = [.. links.SelectMany(Resolve)];
            string[] unlisted = [.. links.SelectMany(FindUnlistedCases)];
            return new CriterionResult(criterion.Id, ToStatus(tests, unlisted), tests) { UnlistedCases = unlisted };
        })];

        IEnumerable<LinkedTest> Resolve(TestLink link) => link.Cases is null
            ? ResolveTest(link.Name, resultsByTest[link.Name])
            : link.Cases.SelectMany(name =>
                ResolveTest(name, resultsByTest[name].Where(result => result.Method == link.Name)));

        IEnumerable<string> FindUnlistedCases(TestLink link) => link.Cases is null
            ? []
            : results.Where(result => result.Method == link.Name).Select(result => result.TestId).Except(link.Cases);

        IEnumerable<LinkedTest> ResolveTest(string testId, IEnumerable<TestResult> found)
        {
            var observation = observations.GetValueOrDefault(testId);
            return found
                .DefaultIfEmpty(new TestResult(testId, TestOutcome.Missing))
                .Select(result => new LinkedTest(
                    testId, result.Outcome, result.Message, observation?.Expected, observation?.Observed));
        }
    }

    internal static CriterionStatus ToStatus(IReadOnlyList<LinkedTest> tests, IReadOnlyList<string> unlistedCases)
    {
        if (tests.Any(test => test.Outcome == TestOutcome.Failed))
        {
            return CriterionStatus.Failed;
        }

        // All() is true for an empty list: a criterion nobody tested must not pass.
        return tests.Count > 0 && unlistedCases.Count == 0 && tests.All(test => test.Outcome == TestOutcome.Passed)
            ? CriterionStatus.Passed
            : CriterionStatus.Unverified;
    }
}
