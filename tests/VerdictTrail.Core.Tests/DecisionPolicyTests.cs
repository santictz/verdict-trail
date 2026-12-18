namespace VerdictTrail.Core.Tests;

public class DecisionPolicyTests
{
    private static readonly CriterionResult Passed = new("AC-01", CriterionStatus.Passed, []);

    [Fact]
    public void IsReadyForReviewWhenEverythingPassedOnGeneratedEvidence()
    {
        var decision = Decide([Passed]);

        Assert.Equal(DecisionStatus.ReadyForReview, decision.Status);
        Assert.Empty(decision.Reasons);
    }

    [Theory]
    [InlineData(CriterionStatus.Failed, "criterion-failed:AC-02")]
    [InlineData(CriterionStatus.Unverified, "criterion-unverified:AC-02")]
    public void IsBlockedByACriterionThatDidNotPass(CriterionStatus status, string reason) =>
        AssertBlocked(Decide([Passed, new CriterionResult("AC-02", status, [])]), reason);

    [Fact]
    public void IsBlockedWhenNoTestsWereDiscovered() =>
        AssertBlocked(Decide([Passed], testCount: 0), "no-tests-discovered");

    [Fact]
    public void IsBlockedByANonZeroExitCodeEvenWhenEveryCriterionPassed() =>
        AssertBlocked(Decide([Passed], exitCode: 2), "test-process-exit-code:2");

    [Fact]
    public void IsBlockedWhenTheExitCodeIsUnknown() =>
        AssertBlocked(Decide([Passed], exitCode: null), "test-exit-code-unknown");

    [Fact]
    public void IsBlockedWhenEvidenceWasImported() =>
        AssertBlocked(Decide([Passed], source: EvidenceSource.Imported), "evidence-not-bound-to-code");

    [Fact]
    public void IsBlockedWhenTheRunTimedOut() =>
        AssertBlocked(Decide([Passed], timedOut: true), "tool-timeout");

    [Fact]
    public void KeepsEveryReason()
    {
        var failed = new CriterionResult("AC-01", CriterionStatus.Failed, []);
        var unverified = new CriterionResult("AC-02", CriterionStatus.Unverified, []);

        AssertBlocked(
            Decide([failed, unverified], testCount: 0, exitCode: null, source: EvidenceSource.Imported, timedOut: true),
            "criterion-failed:AC-01",
            "criterion-unverified:AC-02",
            "no-tests-discovered",
            "test-exit-code-unknown",
            "evidence-not-bound-to-code",
            "tool-timeout");
    }

    private static Decision Decide(
        CriterionResult[] criteria,
        int testCount = 1,
        int? exitCode = 0,
        EvidenceSource source = EvidenceSource.Generated,
        bool timedOut = false) => DecisionPolicy.Decide(criteria, testCount, exitCode, source, timedOut);

    private static void AssertBlocked(Decision decision, params string[] reasons)
    {
        Assert.Equal(DecisionStatus.Blocked, decision.Status);
        Assert.Equal(reasons, decision.Reasons);
    }
}
