using VerdictTrail.Core;
using VerdictTrail.Web.Runs;

namespace VerdictTrail.Web.Tests;

// Run review 22
public class RunCausesTests
{
    // One code for each rank, in the order of the table.
    private static readonly string[] Ranked =
    [
        Reasons.TamperedOrCorrupt, "criterion-failed:AC-01", "approved-checks:criterion-failed:AC-01",
        "approved-checks:build-failed", "checks-changed:tests/A.cs", "tool-timeout", "no-tests-discovered",
        "criterion-unverified:AC-01", "criterion-ambiguous:AC-01", "test-exit-code-unknown",
        "test-process-exit-code:1", Reasons.NotBoundToCode, Reasons.Stale, "something-new",
    ];

    private static string[] Codes(params string[] reasons) =>
        [.. RunCauses.For(RunListExamples.Blocked(reasons)).Select(cause => cause.Code)];

    public static TheoryData<string, string> Neighbors() =>
        [.. Ranked.Zip(Ranked.Skip(1), (first, second) => new TheoryDataRow<string, string>(first, second))];

    // Run review 22a
    [Theory]
    [MemberData(nameof(Neighbors))]
    public void TheLowerRankGoesFirstWhateverTheSuppliedOrder(string first, string second)
    {
        Assert.Equal([first, second], Codes(first, second));
        Assert.Equal([first, second], Codes(second, first));
    }

    // Run review 22a
    [Fact]
    public void EqualRanksKeepTheSuppliedOrder() =>
        Assert.Equal(["criterion-failed:AC-03", "criterion-failed:AC-01", "zeta", "alpha"],
            Codes("zeta", "criterion-failed:AC-03", "alpha", "criterion-failed:AC-01"));

    [Theory]
    [InlineData("evidence-tampered-or-corrupt", "Evidence does not match its inputs")]
    [InlineData("criterion-failed:AC-01", "AC-01 failed")]
    [InlineData("tool-timeout", "The run timed out")]
    [InlineData("approved-checks:criterion-failed:AC-01", "AC-01 failed with the approved tests")]
    [InlineData("approved-checks:build-failed", "The code does not compile with the approved tests")]
    [InlineData("approved-checks:tool-timeout", "The run timed out with the approved tests")]
    [InlineData("checks-changed:tests/A.cs", "tests/A.cs is not as approved")]
    [InlineData("no-tests-discovered", "No tests were discovered")]
    [InlineData("criterion-unverified:AC-02", "AC-02 unverified")]
    [InlineData("criterion-ambiguous:AC-04", "AC-04 has unlisted test cases")]
    [InlineData("test-exit-code-unknown", "The test process exit code is unknown")]
    [InlineData("test-process-exit-code:-1", "The test process exited with code -1")]
    [InlineData("evidence-not-bound-to-code", "The report is not bound to this code")]
    [InlineData("evidence-stale", "Code or specification changed, or the run is from an earlier version")]
    public void KnownCodesReadAsASentence(string code, string text) =>
        Assert.Equal(new RunCause(code, text), Assert.Single(RunCauses.For(RunListExamples.Blocked(code))));

    // Run review 22b. A code matches only if it is exact or carries the text that the table shows.
    [Theory]
    [InlineData("something-new")]
    [InlineData("something-new:AC-01")]
    [InlineData("criterion-failed")]
    [InlineData("criterion-failed:")]
    [InlineData("criterion-failed:  ")]
    [InlineData("criterion-failed-twice:AC-01")]
    [InlineData("evidence-stale:extra")]
    [InlineData("Evidence-Stale")]
    [InlineData("build-failed")]
    [InlineData("checks-changed:")]
    [InlineData("approved-checks")]
    [InlineData("approved-checks:")]
    [InlineData("approved-checks:something-new")]
    [InlineData("approved-checks:approved-checks:tool-timeout")]
    public void AnUnknownCodeIsShownVerbatimAndLast(string code)
    {
        Assert.Equal(new RunCause(code, code), Assert.Single(RunCauses.For(RunListExamples.Blocked(code))));
        Assert.Equal([Reasons.Stale, code], Codes(code, Reasons.Stale));
    }

    // Approved checks 19
    [Fact]
    public void AnyOtherReasonOfTheApprovedRunHasTheRankOfItsReason() =>
        Assert.Equal(["tool-timeout", "approved-checks:tool-timeout", "approved-checks:test-process-exit-code:2", Reasons.Stale],
            Codes(Reasons.Stale, "approved-checks:test-process-exit-code:2", "tool-timeout", "approved-checks:tool-timeout"));

    // Run review 22d. Only the opened criterion knows whether it has linked tests.
    [Fact]
    public void AnUnverifiedCriterionNeverReadsAsAMissingLink() =>
        Assert.DoesNotContain("link", RunCauses.For(RunListExamples.Blocked(RunListExamples.Unverified))[0].Text,
            StringComparison.OrdinalIgnoreCase);

    [Fact]
    public void OptionsAreDistinctAndFollowTheRankAndThenTheCode() =>
        Assert.Equal(["criterion-failed:AC-01", "criterion-failed:AC-02", Reasons.Stale, "alpha", "zeta"],
            RunCauses.Options(["zeta", Reasons.Stale, "criterion-failed:AC-02", "alpha", "criterion-failed:AC-01", Reasons.Stale])
                .Select(cause => cause.Code));
}
