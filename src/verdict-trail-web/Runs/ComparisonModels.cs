namespace VerdictTrail.Web.Runs;

public enum Likeness { Same, Different, Unknown }

public enum CriterionChange { Same, Changed, OnlyBefore, OnlyAfter }

public sealed record InputLikeness(
    Likeness Code, Likeness Variant, Likeness Criteria, Likeness Mapping, Likeness Report);

public sealed record CriterionComparison(
    string Id, CriterionView? Before, CriterionView? After, CriterionChange Change);

/// <summary>A null side was not found. Inputs is null and Criteria is empty in that case.</summary>
public sealed record RunComparison(
    RunSummary? Before, RunSummary? After, InputLikeness? Inputs, IReadOnlyList<CriterionComparison> Criteria);

/// <param name="SameReport">The same verified test report, evaluated with another mapping.</param>
public sealed record ComparisonChoice(RunSummary Run, bool SameReport, string Href);

public sealed record ComparisonChoices(RunSummary From, IReadOnlyList<ComparisonChoice> Others);
