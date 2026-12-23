using VerdictTrail.Core;
using VerdictTrail.Web.Runs;

namespace VerdictTrail.Web.Tests;

/// <summary>One synthetic value for each row of the states table in comparison.md.</summary>
internal static class ComparisonExamples
{
    private static readonly RunDetail Stale = Examples.Details[0];
    private static readonly RunDetail Imported = Examples.Details[1];
    private static readonly RunDetail MissingLinkRun = Examples.Details[2];
    private static readonly RunDetail Corrected = Examples.Details[3];
    private static readonly RunDetail Faulty = Examples.Details[4];
    private static readonly RunDetail Damaged = Examples.Make(
        'f', "Damaged report", 27, new Decision(DecisionStatus.Blocked, [Reasons.TamperedOrCorrupt]));

    private static readonly InputLikeness AllSame =
        new(Likeness.Same, Likeness.Same, Likeness.Same, Likeness.Same, Likeness.Same);

    public static readonly RunComparison FixedDefect = Compare(Faulty, Corrected,
        AllSame with { Variant = Likeness.Different, Report = Likeness.Different }, CriterionChange.Changed);
    public static readonly RunComparison MissingLink = Compare(Corrected, MissingLinkRun,
        AllSame with { Mapping = Likeness.Different }, CriterionChange.Changed);
    public static readonly RunComparison NoDifferences = Compare(
        Corrected, Examples.Make('9', "run-0920", 30, new Decision(DecisionStatus.ReadyForReview, [])),
        AllSame with { Report = Likeness.Different });
    public static readonly RunComparison SameFile = Compare(Corrected, Corrected, AllSame);
    public static readonly RunComparison ImportedSide = Compare(Corrected, Imported,
        AllSame with { Code = Likeness.Unknown, Variant = Likeness.Unknown, Report = Likeness.Different });
    public static readonly RunComparison StaleSide = Compare(Stale, Corrected,
        AllSame with { Code = Likeness.Different, Report = Likeness.Different });
    public static readonly RunComparison DamagedSide = Compare(Corrected, Damaged,
        AllSame with { Report = Likeness.Unknown });
    // The earlier criteria file had no AC-05, so its mapping could not link it either.
    public static readonly RunComparison OneSidedCriterion = NoDifferences with
    {
        Before = Corrected.Summary with { SpecVersion = "1.0", PassedCriteria = 4, TotalCriteria = 4 },
        Inputs = AllSame with
        {
            Criteria = Likeness.Different, Mapping = Likeness.Different, Report = Likeness.Different,
        },
        Criteria = [.. NoDifferences.Criteria.Take(4),
            NoDifferences.Criteria[4] with { Before = null, Change = CriterionChange.OnlyAfter }],
    };
    public static readonly RunComparison BeforeNotFound = new(null, Corrected.Summary, null, []);
    public static readonly RunComparison AfterNotFound = new(Corrected.Summary, null, null, []);
    public static readonly RunComparison NeitherFound = new(null, null, null, []);

    public static readonly ComparisonChoices Choices = new(Corrected.Summary,
    [
        new(MissingLinkRun.Summary, SameReport: true, Link(Corrected, MissingLinkRun)),
        new(Faulty.Summary, SameReport: false, Link(Faulty, Corrected)),
    ], All: 2, Matches: 2, Page: 1, PageCount: 1);
    public static readonly ComparisonChoices NoChoices = new(Corrected.Summary, [], 0, 0, 1, 1);

    private static string Link(RunDetail before, RunDetail after) =>
        $"/compare/{before.Summary.Key}/{after.Summary.Key}";

    private static RunComparison Compare(
        RunDetail before, RunDetail after, InputLikeness inputs, CriterionChange first = CriterionChange.Same) =>
        new(before.Summary, after.Summary, inputs, [.. before.Criteria.Zip(after.Criteria, (a, b) =>
            new CriterionComparison(b.Id, a, b, b.Id == "AC-01" ? first : CriterionChange.Same))]);
}
