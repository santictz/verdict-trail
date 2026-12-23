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

/// <summary>What the person asked to see of the other runs. Page starts at 1. Kept for one visit and never put in the URL.</summary>
public sealed record ChoiceQuery(string Search = "", int Page = 1);

/// <param name="Others">One page, the ones with the same report first.</param>
/// <param name="All">Every other run.</param>
/// <param name="Matches">The ones that the search leaves.</param>
public sealed record ComparisonChoices(
    RunSummary From, IReadOnlyList<ComparisonChoice> Others, int All, int Matches, int Page, int PageCount);
