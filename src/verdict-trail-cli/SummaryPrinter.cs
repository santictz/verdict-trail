using VerdictTrail.Core;

namespace VerdictTrail.Cli;

internal static class SummaryPrinter
{
    public static void Print(Evidence evidence, Specification specification, TextWriter output)
    {
        foreach (var (criterion, result) in specification.Criteria.Zip(evidence.Criteria))
        {
            output.WriteLine($"  {Clean(criterion.Id)}  {StatusText.Of(result.Status),-10}  {Clean(criterion.Title)}");
            if (result.Tests.Count == 0)
            {
                output.WriteLine("         no linked test");
            }

            foreach (var name in result.UnlistedCases)
            {
                output.WriteLine($"         {Clean(name)}: not listed in the links");
            }

            foreach (var test in result.Tests.Where(test => test.Outcome != TestOutcome.Passed))
            {
                output.WriteLine($"         {Clean(test.TestId)}: {StatusText.Of(test.Outcome)}");
                if (test.Expected is not null && test.Observed is not null)
                {
                    output.WriteLine($"         expected {Clean(test.Expected)}, observed {Clean(test.Observed)}");
                }
            }
        }

        output.WriteLine($"  Evidence:  {evidence.Source.ToString().ToUpperInvariant()}");
        if (evidence.Approved is { } approved)
        {
            PrintApproved(evidence, approved, output);
        }

        PrintDecision(evidence.Decision, output);
    }

    private static void PrintApproved(Evidence evidence, ApprovedRun approved, TextWriter output)
    {
        output.WriteLine($"  Approved checks:  compared with {approved.Revision}");
        foreach (var difference in approved.Differences.Where(difference => !difference.Blocks))
        {
            output.WriteLine($"    {Clean(difference.Path)}: {StatusText.Of(difference.Kind)}");
        }

        var current = evidence.Criteria.ToDictionary(result => result.CriterionId, result => result.Status);
        foreach (var result in approved.Criteria.Where(result =>
            !current.TryGetValue(result.CriterionId, out var status) || status != result.Status))
        {
            var values = result.Tests
                .Where(test => test.Outcome != TestOutcome.Passed && test.Expected is not null && test.Observed is not null)
                .Select(test => $"expected {Clean(test.Expected!)}, observed {Clean(test.Observed!)}")
                .ToArray();
            output.WriteLine($"  {Clean(result.CriterionId)}  {StatusText.Of(result.Status),-10}  with the approved tests"
                + (values.Length == 0 ? "" : $": {string.Join("; ", values)}"));
        }
    }

    public static void PrintDecision(Decision decision, TextWriter output)
    {
        output.WriteLine($"  Decision:  {StatusText.Of(decision.Status)}");
        foreach (var reason in decision.Reasons)
        {
            output.WriteLine($"    - {Clean(reason)}");
        }
    }

    // Values come from files, and control characters could rewrite the terminal.
    public static string Clean(string text) =>
        string.Concat(text.Select(character => char.IsControl(character) ? '?' : character));
}
