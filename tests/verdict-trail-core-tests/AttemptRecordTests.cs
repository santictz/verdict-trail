namespace VerdictTrail.Core.Tests;

/// <summary>
/// Attempts 15 of specs/agent-workflow/attempts.md and Corrections 16 of corrections.md: a record cannot say what did not
/// happen.
/// </summary>
public class AttemptRecordTests
{
    private const AttemptStepResult Passed = AttemptStepResult.Passed;
    private const AttemptStepResult Failed = AttemptStepResult.Failed;
    private const AttemptStepResult TimedOut = AttemptStepResult.TimedOut;

    private const string Run = "checkout/artifacts/runs/20261224T000001Z-11111111";

    private static readonly string Hash = new('b', 64);

    private static readonly AttemptFile Evidence = new($"{Run}/evidence.json", Hash);

    private static readonly AttemptRecord Ready = new(
        "20261224T000000Z-00000000", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, new string('a', 40), new string('c', 40),
        ["samples/Reservations.Api/"], Hash, Hash, "criteria.json", Hash, "links.json", Hash, "git version 2", "10.0.404",
        new string('a', 40), AttemptOutcome.ReadyForReview, [], Steps(7), Evidence);

    public static TheoryData<string, AttemptRecord> Possible => new()
    {
        { "ready", Ready },
        { "a path as a person can write it", Ready with { CriteriaPath = "./specs/a..b/criteria.json", LinksPath = @"samples\Reservations.Api.Tests\links.json" } },
        { "incomplete", Ready with { Outcome = AttemptOutcome.Incomplete, FinishedAtUtc = null, Steps = [], Evidence = null } },
        { "criterion", Blocked(["criterion-failed:AC-01"], [.. Steps(4), Step("verify", Failed), Step("recheck")], Evidence) },
        { "build", Blocked(["build-failed"], [.. Steps(3), Step("build", Failed), Step("recheck")], null) },
        { "scope", Ready with { Outcome = AttemptOutcome.NeedsPerson, Reasons = ["checks-changed:a"], Steps = [Step("compare", Failed)], Evidence = null } },
        { "bundle", Stopped("attempt-stopped:compare", [Step("compare", Failed)], null) },
        { "a program that cannot start", Stopped("attempt-stopped:restore", [.. Steps(2), Step("restore", Failed) with { ExitCode = null, Log = null }], null) },
        { "suite without a report", Stopped("attempt-stopped:verify", [.. Steps(4), Step("verify", Failed)], null) },
        { "suite that did not start", Stopped("attempt-stopped:verify", [.. Steps(4), Step("verify", Failed) with { ExitCode = null, Log = null }], null) },
        { "code that changed", Stopped("attempt-stopped:verify", [.. Steps(4), Step("verify", Failed) with { ExitCode = 0 }], null) },
        { "suite", Stopped("attempt-stopped:verify", [.. Steps(4), Step("verify", TimedOut)], Evidence) },
        { "checks", Stopped("shared-checks-failed", [.. Steps(5), Step("shared-checks", Failed)], Evidence) },
        { "checks out of time", Stopped("attempt-stopped:shared-checks", [.. Steps(5), Step("shared-checks", TimedOut)], Evidence) },
        { "recheck", Stopped("attempt-stopped:recheck", [.. Steps(6), Step("recheck", Failed)], Evidence) },
    };

    public static TheoryData<string, AttemptRecord> Impossible => new()
    {
        { "ready with reasons", Ready with { Reasons = ["criterion-failed:AC-01"] } },
        { "ready without evidence", Ready with { Evidence = null } },
        { "ready without the shared checks", Ready with { Steps = [.. Steps(5), Step("recheck")] } },
        { "ready without the last check", Ready with { Steps = Steps(6) } },
        { "ready with a failed step", Ready with { Steps = [.. Steps(5), Step("shared-checks", Failed), Step("recheck")] } },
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
        { "failed checks as a stop", Stopped("attempt-stopped:shared-checks", [.. Steps(5), Step("shared-checks", Failed)], Evidence) },
        { "an unknown step", Ready with { Steps = [.. Steps(6), Step("other")] } },
        { "steps out of order", Ready with { Steps = [.. Steps(7).Reverse()] } },
        { "an incomplete attempt with steps", Ready with { Outcome = AttemptOutcome.Incomplete, FinishedAtUtc = null, Evidence = null } },
        { "an incomplete attempt with evidence", Ready with { Outcome = AttemptOutcome.Incomplete, FinishedAtUtc = null, Steps = [] } },
        { "another verifier", Ready with { ToolRevision = new string('d', 40) } },
        { "an id that is a path", Ready with { AttemptId = "../20261224T000000Z-00000000" } },
        { "nothing allowed", Ready with { AllowedPaths = [] } },
        { "an allowed path outside", Ready with { AllowedPaths = ["../"] } },
        { "no criteria", Ready with { CriteriaPath = "" } },
        { "no links", Ready with { LinksPath = " " } },
        { "criteria with a complete path", Ready with { CriteriaPath = "/etc/criteria.json" } },
        { "links with a complete path on Windows", Ready with { LinksPath = @"C:\links.json" } },
        { "links from the root of a drive", Ready with { LinksPath = @"\links.json" } },
        { "criteria outside", Ready with { CriteriaPath = "specs/../../criteria.json" } },
        { "links outside", Ready with { LinksPath = @"..\links.json" } },
        { "criteria that the agent may change", Ready with { CriteriaPath = "samples/Reservations.Api/criteria.json" } },
        { "links that the agent may change", Ready with { LinksPath = @".\Samples//reservations.api\links.json" } },
        { "criteria that are the folder that the agent may change", Ready with { CriteriaPath = "samples/Reservations.Api/" } },
        { "criteria that are that folder in another way", Ready with { CriteriaPath = "samples/Reservations.Api/." } },
        { "criteria with the name of that folder", Ready with { CriteriaPath = "samples/reservations.api" } },
        { "links that are the repository", Ready with { LinksPath = "." } },
        { "links that are a folder", Ready with { LinksPath = @"specs\" } },
        { "no version of Git", Ready with { GitVersion = "" } },
        { "no version of the SDK", Ready with { SdkVersion = "" } },
        { "evidence in another place", Ready with { Evidence = Evidence with { Path = "/etc/passwd" } } },
        { "evidence outside", Ready with { Evidence = Evidence with { Path = $"../other/{Run}/evidence.json" } } },
        { "evidence of another run", Ready with { Evidence = Evidence with { Path = Evidence.Path.Replace("11111111", "22222222") } } },
        { "a log in another place", Changed("build", step => step with { Log = new("/etc/passwd", Hash) }) },
        { "a command without its log", Changed("build", step => step with { Log = null }) },
        { "a command without its exit code", Changed("verify", step => step with { ExitCode = null }) },
        { "a command that passed with 1", Changed("shared-checks", step => step with { ExitCode = 1 }) },
        { "a comparison with an exit code", Changed("compare", step => step with { ExitCode = 0 }) },
        { "a checkout with a log", Changed("checkout", step => step with { Log = new("build.log", Hash) }) },
        { "a timeout with an exit code", Stopped("attempt-stopped:build", [.. Steps(3), Step("build", TimedOut) with { ExitCode = 0 }], null) },
        { "a comparison out of time", Stopped("attempt-stopped:compare", [Step("compare", TimedOut)], null) },
        { "failed checks with 0", Stopped("shared-checks-failed", [.. Steps(5), Step("shared-checks", Failed) with { ExitCode = 0 }], Evidence) },
        { "failed checks without evidence", Stopped("shared-checks-failed", [.. Steps(5), Step("shared-checks", Failed)], null) },
        { "a suite without a report but with evidence", Stopped("attempt-stopped:verify", [.. Steps(4), Step("verify", Failed)], Evidence) },
        { "a failed build that stops", Stopped("attempt-stopped:build", [.. Steps(3), Step("build", Failed)], null) },
        { "a step after one that failed", Stopped("attempt-stopped:checkout", [Step("compare", Failed), Step("checkout", Failed)], null) },
        { "a last check after a timeout", Stopped("attempt-stopped:recheck", [.. Steps(4), Step("verify", TimedOut), Step("recheck", Failed)], Evidence) },
        { "a last check without the suite", Stopped("attempt-stopped:recheck", [.. Steps(4), Step("recheck", Failed)], null) },
        { "shared checks after a failed build", Blocked(["build-failed"], [.. Steps(3), Step("build", Failed), Step("shared-checks"), Step("recheck")], null) },
        { "shared checks after a failed suite", Blocked(["criterion-failed:AC-01"], [.. Steps(4), Step("verify", Failed), Step("shared-checks"), Step("recheck")], Evidence) },
        { "a build that did not start and blocks", Blocked(["build-failed"], [.. Steps(3), Step("build", Failed) with { ExitCode = null, Log = null }, Step("recheck")], null) },
        { "a blocked suite with the reason of a build", Blocked(["build-failed"], [.. Steps(4), Step("verify", Failed), Step("recheck")], Evidence) },
        { "a blocked suite with the reason of a stop", Blocked(["attempt-stopped:verify"], [.. Steps(4), Step("verify", Failed), Step("recheck")], Evidence) },
        { "a blocked suite out of time", Blocked(["criterion-unverified:AC-01", "tool-timeout"], [.. Steps(4), Step("verify", Failed), Step("recheck")], Evidence) },
        { "a step with a result that does not exist", Blocked(["build-failed"], [.. Steps(3), Step("build", Failed) with { Result = (AttemptStepResult)9 }, Step("recheck")], null) },
        { "a stop with a result that does not exist", Stopped("attempt-stopped:compare", [Step("compare", Failed) with { Result = (AttemptStepResult)9 }], null) },
        { "scope without a path", Ready with { Outcome = AttemptOutcome.NeedsPerson, Reasons = ["checks-changed:"], Steps = [Step("compare", Failed)], Evidence = null } },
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
    [InlineData("\"criteriaPath\": \"criteria.json\"", "\"criteriaPath\": \"/etc/criteria.json\"")]
    [InlineData("\"linksPath\": \"links.json\"", "\"linksPath\": \"samples/Reservations.Api/links.json\"")]
    [InlineData("\"result\": \"passed\"", "\"result\": \"other\"")]
    [InlineData("\"result\": \"passed\"", "\"result\": 0")]
    public void AnAlteredFileIsRefused(string text, string replacement)
    {
        var json = Ready.ToJson();
        Assert.Contains(text, json);

        Assert.Throws<InvalidInputException>(() => AttemptRecord.Parse(json.Replace(text, replacement)));
    }

    [Fact]
    public void AnAlteredReasonIsRefused()
    {
        var json = Blocked(["criterion-failed:AC-01"], [.. Steps(4), Step("verify", Failed), Step("recheck")], Evidence).ToJson();

        Assert.Throws<InvalidInputException>(() => AttemptRecord.Parse(json.Replace("criterion-failed:AC-01", "tool-timeout")));
    }

    private static AttemptRecord Blocked(string[] reasons, AttemptStep[] steps, AttemptFile? evidence) =>
        Ready with { Outcome = AttemptOutcome.Blocked, Reasons = reasons, Steps = steps, Evidence = evidence };

    private static AttemptRecord Stopped(string reason, AttemptStep[] steps, AttemptFile? evidence) =>
        Ready with { Outcome = AttemptOutcome.Stopped, Reasons = [reason], Steps = steps, Evidence = evidence };

    private static AttemptRecord Changed(string name, Func<AttemptStep, AttemptStep> change) =>
        Ready with { Steps = [.. Steps(7).Select(step => step.Name == name ? change(step) : step)] };

    // As the command writes it: only a command that finished has an exit code, and only one that started has a log.
    private static AttemptStep Step(string name, AttemptStepResult result = Passed)
    {
        var log = name switch
        {
            "restore" or "build" => $"{name}.log",
            "verify" => $"{Run}/test-output.log",
            "shared-checks" => "checks.log",
            _ => null,
        };
        int? exitCode = result switch { Passed => 0, Failed => 1, _ => null };
        return log is null ? new(name, result, null, null) : new(name, result, exitCode, new(log, Hash));
    }

    private static AttemptStep[] Steps(int count) => [.. AttemptSteps.InOrder.Take(count).Select(name => Step(name))];
}
