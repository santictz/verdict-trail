using System.Text;
using System.Text.RegularExpressions;
using VerdictTrail.Core;

namespace VerdictTrail.Cli;

internal static partial class MarkdownReport
{
    public static string Render(Evidence evidence, Specification specification)
    {
        var report = new StringBuilder();
        report.Append($"## VerdictTrail: {StatusText.Of(evidence.Decision.Status)}\n\n");

        report.Append("| Criterion | Status | Title | Expected and observed |\n|---|---|---|---|\n");
        foreach (var (criterion, result) in specification.Criteria.Zip(evidence.Criteria))
        {
            var observations = result.Tests
                .Where(test => test.Outcome != TestOutcome.Passed && test.Expected is not null && test.Observed is not null)
                .Select(test => $"expected {Escape(test.Expected!)}, observed {Escape(test.Observed!)}");
            report.Append(
                $"| {Escape(criterion.Id)} | {StatusText.Of(result.Status)} | {Escape(criterion.Title)} | {string.Join("; ", observations)} |\n");
        }

        if (evidence.Decision.Reasons.Count > 0)
        {
            report.Append("\nReasons:\n\n");
            foreach (var reason in evidence.Decision.Reasons)
            {
                report.Append($"- {Code(reason)}\n");
            }
        }

        if (evidence.Approved is { } approved)
        {
            AppendApproved(report, evidence, approved);
        }

        report.Append($"\nRun {Code(evidence.RunId)}, {evidence.Source.ToString().ToLowerInvariant()} evidence");
        if (evidence is { Subject: { } subject, Execution: { } execution })
        {
            var state = subject.WorkingTreeDirty ? " with uncommitted changes" : "";
            report.Append($"""
                .

                - Commit: {Code(subject.Commit)}{state}
                - Tree SHA-256: {Code(subject.TreeSha256)}
                - Variant: {Code(subject.Variant)}
                - Suite: {Code(execution.SuitePath)}
                - .NET SDK {Code(execution.SdkVersion)}, VerdictTrail {Code(execution.ToolVersion)}
                - Started {execution.StartedAtUtc:u}, finished {execution.FinishedAtUtc:u}

                """);
        }
        else
        {
            report.Append(": nothing ties it to the current code.\n");
        }

        return report.ToString();
    }

    private static void AppendApproved(StringBuilder report, Evidence evidence, ApprovedRun approved)
    {
        report.Append($"\n### Approved checks\n\nCompared with {Code(approved.Revision)}.\n");
        if (approved.BuildFailed)
        {
            report.Append("\nThe code does not compile with the approved tests.\n");
        }
        else
        {
            var current = evidence.Criteria.ToDictionary(result => result.CriterionId, result => StatusText.Of(result.Status));
            report.Append("\n| Approved criterion | Current tests | Approved tests |\n|---|---|---|\n");
            foreach (var result in approved.Criteria)
            {
                report.Append(
                    $"| {Escape(result.CriterionId)} | {current.GetValueOrDefault(result.CriterionId, "not there")} | {StatusText.Of(result.Status)} |\n");
            }
        }

        if (approved.Differences.Count > 0)
        {
            report.Append("\nNot as approved:\n\n");
            foreach (var difference in approved.Differences)
            {
                report.Append($"- {Code(difference.Path)}: {StatusText.Of(difference.Kind)}\n");
            }
        }
    }

    private static string Escape(string text) =>
        MarkdownCharacters().Replace(LineBreaksAndControls().Replace(text, " "), @"\$0");

    // A backtick cannot be escaped inside a code span.
    private static string Code(string text) => $"`{LineBreaksAndControls().Replace(text, " ").Replace('`', '\'')}`";

    [GeneratedRegex(@"[\\`*_{}\[\]<>|#~&]")]
    private static partial Regex MarkdownCharacters();

    [GeneratedRegex(@"\p{Cc}+")]
    private static partial Regex LineBreaksAndControls();
}
