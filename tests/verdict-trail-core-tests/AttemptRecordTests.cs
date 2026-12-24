namespace VerdictTrail.Core.Tests;

/// <summary>Attempts 15 of specs/agent-workflow/attempts.md: a record cannot say what did not happen.</summary>
public class AttemptRecordTests
{
    private const AttemptStepResult Passed = AttemptStepResult.Passed;
    private const AttemptStepResult Failed = AttemptStepResult.Failed;
    private const AttemptStepResult TimedOut = AttemptStepResult.TimedOut;

    private static readonly string Hash = new('b', 64);

    private static readonly AttemptFile Evidence = new("checkout/artifacts/runs/one/evidence.json", Hash);

    private static readonly AttemptRecord Ready = new(
        "20261224T000000Z-00000000", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, new string('a', 40), new string('c', 40),
        ["samples/Reservations.Api/"], Hash, Hash, "criteria.json", Hash, "links.json", Hash, "git version 2", "10.0.404",
        new string('a', 40), AttemptOutcome.ReadyForReview, [], Steps(7), Evidence);

    public static TheoryData<string, AttemptRecord> Possible => new()
    {
        { "ready", Ready },
        { "incomplete", Ready with { Outcome = AttemptOutcome.Incomplete, FinishedAtUtc = null, Steps = [], Evidence = null } },
        { "criterion", Blocked(["criterion-failed:AC-01"], [.. Steps(4), Step("verify", Failed), Step("recheck")], Evidence) },
        { "build", Blocked(["build-failed"], [.. Steps(3), Step("build", Failed), Step("recheck")], null) },
        { "scope", Ready with { Outcome = AttemptOutcome.NeedsPerson, Reasons = ["checks-changed:a"], Steps = [Step("compare", Failed)], Evidence = null } },
        { "bundle", Stopped("attempt-stopped:compare", [Step("compare", Failed)], null) },
        { "suite", Stopped("attempt-stopped:verify", [.. Steps(4), Step("verify", TimedOut)], Evidence) },
        { "checks", Stopped("shared-checks-failed", [.. Steps(5), Step("shared-checks", Failed, 1)], Evidence) },
        { "checks out of time", Stopped("attempt-stopped:shared-checks", [.. Steps(5), Step("shared-checks", TimedOut)], Evidence) },
        { "recheck", Stopped("attempt-stopped:recheck", [.. Steps(6), Step("recheck", Failed)], Evidence) },
    };

    public static TheoryData<string, AttemptRecord> Impossible => new()
    {
        { "ready with reasons", Ready with { Reasons = ["criterion-failed:AC-01"] } },
        { "ready without evidence", Ready with { Evidence = null } },
        { "ready without the shared checks", Ready with { Steps = [.. Steps(5), Step("recheck")] } },
        { "ready without the last check", Ready with { Steps = Steps(6) } },
        { "ready with a failed step", Ready with { Steps = [.. Steps(5), Step("shared-checks", Failed, 1), Step("recheck")] } },
        { "ready without an end", Ready with { FinishedAtUtc = null } },
        { "incomplete with an end", Ready with { Outcome = AttemptOutcome.Incomplete } },
        { "blocked without reasons", Blocked([], [.. Steps(4), Step("verify", Failed), Step("recheck")], Evidence) },
        { "blocked without the last check", Blocked(["build-failed"], [.. Steps(3), Step("build", Failed)], null) },
        { "blocked by the restore", Blocked(["build-failed"], [Step("compare"), Step("checkout"), Step("restore", Failed), Step("recheck")], null) },
        { "a build failure with evidence", Blocked(["build-failed"], [.. Steps(3), Step("build", Failed), Step("recheck")], Evidence) },
        { "scope with another reason", Ready with { Outcome = AttemptOutcome.NeedsPerson, Reasons = ["build-failed"], Steps = [Step("compare", Failed)], Evidence = null } },
        { "scope after a checkout", Ready with { Outcome = AttemptOutcome.NeedsPerson, Reasons = ["checks-changed:a"], Steps = Steps(2), Evidence = null } },
        { "stopped at another step", Stopped("attempt-stopped:build", [Step("compare", Failed)], null) },
        { "stopped without a failure", Stopped("attempt-stopped:compare", Steps(1), null) },
        { "failed checks as a stop", Stopped("attempt-stopped:shared-checks", [.. Steps(5), Step("shared-checks", Failed, 1)], Evidence) },
        { "an unknown step", Ready with { Steps = [.. Steps(6), Step("other")] } },
        { "steps out of order", Ready with { Steps = [.. Steps(7).Reverse()] } },
        { "a short revision", Ready with { CandidateRevision = "abc" } },
        { "a short hash", Ready with { BundleSha256 = "abc" } },
        { "a short hash of a file", Ready with { Evidence = Evidence with { Sha256 = "abc" } } },
    };

    [Theory]
    [MemberData(nameof(Possible), DisableDiscoveryEnumeration = true)]
    public void WhatCanHappenIsReadAsItWasWritten(string name, AttemptRecord record)
    {
        Assert.NotEmpty(name);
        Assert.Equal(record.ToJson(), AttemptRecord.Parse(record.ToJson()).ToJson());
    }

    [Theory]
    [MemberData(nameof(Impossible), DisableDiscoveryEnumeration = true)]
    public void WhatCannotHappenIsRefused(string name, AttemptRecord record)
    {
        Assert.NotEmpty(name);
        Assert.Throws<InvalidInputException>(record.ToJson);
    }

    [Theory]
    [InlineData("\"outcome\": \"ready-for-review\"", "\"outcome\": \"blocked\"")]
    [InlineData("\"outcome\": \"ready-for-review\"", "\"outcome\": \"ReadyForReview\"")]
    [InlineData("\"schemaVersion\": 1", "\"schemaVersion\": 2")]
    [InlineData("\"schemaVersion\": 1", "\"schemaVersion\": 1, \"other\": 1")]
    [InlineData("\"gitVersion\": \"git version 2\",", "")]
    [InlineData("{", "")]
    public void AnAlteredFileIsRefused(string text, string replacement)
    {
        var json = Ready.ToJson();
        Assert.Contains(text, json);

        Assert.Throws<InvalidInputException>(() => AttemptRecord.Parse(json.Replace(text, replacement)));
    }

    private static AttemptRecord Blocked(string[] reasons, AttemptStep[] steps, AttemptFile? evidence) =>
        Ready with { Outcome = AttemptOutcome.Blocked, Reasons = reasons, Steps = steps, Evidence = evidence };

    private static AttemptRecord Stopped(string reason, AttemptStep[] steps, AttemptFile? evidence) =>
        Ready with { Outcome = AttemptOutcome.Stopped, Reasons = [reason], Steps = steps, Evidence = evidence };

    private static AttemptStep Step(string name, AttemptStepResult result = Passed, int? exitCode = null) => new(name, result, exitCode, Log: null);

    private static AttemptStep[] Steps(int count) => [.. AttemptSteps.InOrder.Take(count).Select(name => Step(name))];
}
