using VerdictTrail.Core;
namespace VerdictTrail.Web.Runs;
public abstract record ViewState<T>
{
    public sealed record Loading : ViewState<T>;
    public sealed record Failed(string Message) : ViewState<T>;
    public sealed record Ready(T Value) : ViewState<T>;
}

public sealed record RunSummary(
    string Key, string RunId, DateTimeOffset CreatedAtUtc, EvidenceSource Source,
    string? Commit, bool WorkingTreeDirty, string? Variant,
    string SpecVersion, string LinksPath, int? TestCount,
    int PassedCriteria, int TotalCriteria, Decision Recorded, Decision Current);

public sealed record UnreadableRun(string Path, string Problem);

public sealed record RunList(IReadOnlyList<RunSummary> Runs, IReadOnlyList<UnreadableRun> Unreadable);

public sealed record CriterionText(string Title, string Given, string When, string Then);

public sealed record CriterionView(
    string Id, CriterionText? Text, CriterionStatus Status,
    IReadOnlyList<LinkedTest> Tests, IReadOnlyList<string> UnlistedCases);

public sealed record RunDetail(
    RunSummary Summary, string? TrxPath, IReadOnlyList<CriterionView> Criteria);

/// <summary>Recorded hashes. They only tell whether two runs share an input and are never shown.</summary>
/// <param name="TreeSha256">Null when the evidence is imported.</param>
/// <param name="ReportSha256">Null without a report, or when the file no longer matches its hash.</param>
public sealed record RunInputs(string? TreeSha256, string CriteriaSha256, string LinksSha256, string? ReportSha256);
