using VerdictTrail.Core;

namespace VerdictTrail.Workspace;

internal sealed record SpecificationFiles(Specification Specification, SourceFile Criteria, SourceFile Links)
{
    public static SpecificationFiles Read(Repository repository, string criteriaPath, string linksPath)
    {
        var criteria = repository.Read(criteriaPath);
        var links = repository.Read(linksPath);
        return new SpecificationFiles(Specification.Parse(criteria.Text, links.Text), criteria, links);
    }
}

/// <summary>What a test run left behind. <see cref="Trx"/> is null when the run ended without a report.</summary>
internal sealed record TestReport(SourceFile? Trx, SourceFile? Observations, int? ExitCode, bool TimedOut = false);

/// <summary>What a person approved and how the working tree differs from it.</summary>
internal sealed record ApprovedComparison(
    string Revision, string ApprovalSha256, IReadOnlyList<string> AllowedPaths, IReadOnlyList<CheckDifference> Differences);

internal static class EvidenceComposer
{
    /// <param name="subject">The code that was tested, or null when the report was imported.</param>
    /// <param name="execution">How it was tested, or null when the report was imported.</param>
    public static Evidence Compose(
        string runId,
        DateTimeOffset createdAtUtc,
        EvidenceSubject? subject,
        EvidenceExecution? execution,
        SpecificationFiles files,
        TestReport report)
    {
        var source = subject is null ? EvidenceSource.Imported : EvidenceSource.Generated;
        var (criteria, testCount) = Evaluate(files.Specification, report);
        return new Evidence(
            runId,
            createdAtUtc,
            source,
            subject,
            execution,
            Describe(files, report),
            criteria,
            DecisionPolicy.Decide(criteria, testCount, report.ExitCode, source, report.TimedOut));
    }

    /// <summary>Adds the run of the approved tests to the evidence of the current run.</summary>
    /// <param name="files">The approved criteria and links, as they were kept in the folder of the run.</param>
    /// <param name="report">Null when the code did not compile with the approved tests.</param>
    public static Evidence WithApproved(
        Evidence current, ApprovedComparison comparison, SpecificationFiles files, TestReport? report)
    {
        IReadOnlyList<CriterionResult> criteria = [];
        IReadOnlyList<string> reasons = [Reasons.BuildFailed];
        if (report is not null)
        {
            (criteria, var testCount) = Evaluate(files.Specification, report);
            reasons = DecisionPolicy.Decide(
                criteria, testCount, report.ExitCode, EvidenceSource.Generated, report.TimedOut).Reasons;
        }

        return current with
        {
            Approved = new ApprovedRun(
                comparison.Revision,
                comparison.ApprovalSha256,
                comparison.AllowedPaths,
                comparison.Differences,
                files.Specification.Suite,
                Describe(files, report ?? new TestReport(Trx: null, Observations: null, ExitCode: null)),
                BuildFailed: report is null,
                criteria),
            Decision = DecisionPolicy.WithApprovedChecks(current.Decision, comparison.Differences, reasons),
        };
    }

    private static (IReadOnlyList<CriterionResult> Criteria, int TestCount) Evaluate(Specification specification, TestReport report)
    {
        IReadOnlyList<TestResult> results = report.Trx is null
            ? []
            : TrxReader.Read(new MemoryStream(report.Trx.Content));
        var observations = ObservationsReader.Read(report.Observations?.Text ?? "");
        return (CriterionEvaluator.Evaluate(specification, results, observations), results.Count);
    }

    private static EvidenceInputs Describe(SpecificationFiles files, TestReport report) => new(
        files.Specification.SpecVersion,
        files.Criteria.RelativePath,
        files.Criteria.Sha256,
        files.Links.RelativePath,
        files.Links.Sha256,
        report.Trx?.RelativePath,
        report.Trx?.Sha256,
        report.Observations?.RelativePath,
        report.Observations?.Sha256,
        report.ExitCode);
}
