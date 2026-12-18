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
        IReadOnlyList<TestResult> results = report.Trx is null
            ? []
            : TrxReader.Read(new MemoryStream(report.Trx.Content));
        var observations = ObservationsReader.Read(report.Observations?.Text ?? "");
        var criteria = CriterionEvaluator.Evaluate(files.Specification, results, observations);

        return new Evidence(
            runId,
            createdAtUtc,
            source,
            subject,
            execution,
            new EvidenceInputs(
                files.Specification.SpecVersion,
                files.Criteria.RelativePath,
                files.Criteria.Sha256,
                files.Links.RelativePath,
                files.Links.Sha256,
                report.Trx?.RelativePath,
                report.Trx?.Sha256,
                report.Observations?.RelativePath,
                report.Observations?.Sha256,
                report.ExitCode),
            criteria,
            DecisionPolicy.Decide(criteria, results.Count, report.ExitCode, source, report.TimedOut));
    }
}
