namespace SpecProof.Core;

/// <summary><see cref="Missing"/> is never read from a report: it marks a linked test with no result.</summary>
public enum TestOutcome
{
    Passed,
    Failed,
    NotExecuted,
    Missing,
}

public sealed record TestResult(string TestId, TestOutcome Outcome, string? Message = null);
