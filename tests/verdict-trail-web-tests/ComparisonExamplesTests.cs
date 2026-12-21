using VerdictTrail.Core;
using VerdictTrail.Web.Runs;

namespace VerdictTrail.Web.Tests;

// An example that contradicts itself would let a view look right for the wrong reason.
public class ComparisonExamplesTests
{
    public static TheoryData<string> Compared => [.. typeof(ComparisonExamples).GetFields()
        .Where(example => example.GetValue(null) is RunComparison { Inputs: not null })
        .Select(example => example.Name)];

    [Theory]
    [MemberData(nameof(Compared))]
    public void SummariesAgreeWithTheirCriteriaAndInputs(string name)
    {
        var comparison = (RunComparison)typeof(ComparisonExamples).GetField(name)!.GetValue(null)!;
        var (before, after) = (comparison.Before!, comparison.After!);
        AssertSide(before, comparison.Criteria.Select(item => item.Before));
        AssertSide(after, comparison.Criteria.Select(item => item.After));

        var variant = before.Variant is null || after.Variant is null ? Likeness.Unknown
            : before.Variant == after.Variant ? Likeness.Same : Likeness.Different;
        Assert.Equal(variant, comparison.Inputs!.Variant);
        Assert.All(comparison.Criteria, item => Assert.Equal(item switch
        {
            { Before: null } => CriterionChange.OnlyAfter,
            { After: null } => CriterionChange.OnlyBefore,
            _ => item.Before.Status == item.After.Status ? CriterionChange.Same : CriterionChange.Changed,
        }, item.Change));
    }

    private static void AssertSide(RunSummary run, IEnumerable<CriterionView?> side)
    {
        CriterionView[] criteria = [.. side.OfType<CriterionView>()];
        Assert.Equal(criteria.Length, run.TotalCriteria);
        Assert.Equal(criteria.Count(item => item.Status == CriterionStatus.Passed), run.PassedCriteria);
        Assert.Equal(
            criteria.Where(item => item.Status != CriterionStatus.Passed)
                .Select(item => $"criterion-{item.Status.ToString().ToLowerInvariant()}:{item.Id}"),
            run.Current.Reasons.Where(reason => reason.StartsWith("criterion-", StringComparison.Ordinal)));
    }
}
