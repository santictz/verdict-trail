namespace VerdictTrail.Core;

/// <summary><see cref="Missing"/> is never read from a report: it marks a linked test with no result.</summary>
public enum TestOutcome
{
    Passed,
    Failed,
    NotExecuted,
    Missing,
}

/// <param name="TestId">The display name, which is unique for each theory case.</param>
/// <param name="Method">The test method behind the name, when the report provides it.</param>
public sealed record TestResult(string TestId, TestOutcome Outcome, string? Message = null, string? Method = null);
