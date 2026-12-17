using SpecProof.Core;

namespace SpecProof.Cli;

internal static class SummaryPrinter
{
    public static void Print(Evidence evidence, Specification specification, TextWriter output)
    {
        foreach (var (criterion, result) in specification.Criteria.Zip(evidence.Criteria))
        {
            output.WriteLine($"  {Clean(criterion.Id)}  {ToText(result.Status),-10}  {Clean(criterion.Title)}");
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
                output.WriteLine($"         {Clean(test.TestId)}: {ToText(test.Outcome)}");
                if (test.Expected is not null && test.Observed is not null)
                {
                    output.WriteLine($"         expected {Clean(test.Expected)}, observed {Clean(test.Observed)}");
                }
            }
        }

        output.WriteLine($"  Evidence:  {evidence.Source.ToString().ToUpperInvariant()}");
        PrintDecision(evidence.Decision, output);
    }

    public static void PrintDecision(Decision decision, TextWriter output)
    {
        output.WriteLine($"  Decision:  {ToText(decision.Status)}");
        foreach (var reason in decision.Reasons)
        {
            output.WriteLine($"    - {Clean(reason)}");
        }
    }

    private static string ToText(CriterionStatus status) => status.ToString().ToUpperInvariant();

    private static string ToText(TestOutcome outcome) => outcome switch
    {
        TestOutcome.NotExecuted => "not executed",
        TestOutcome.Missing => "missing from the results",
        _ => outcome.ToString().ToLowerInvariant(),
    };

    private static string ToText(DecisionStatus status) =>
        status == DecisionStatus.ReadyForReview ? "READY FOR REVIEW" : "BLOCKED";

    // Values come from files, and control characters could rewrite the terminal.
    private static string Clean(string text) =>
        string.Concat(text.Select(character => char.IsControl(character) ? '?' : character));
}
