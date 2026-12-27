using System.Text;
using System.Text.Json.Nodes;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

/// <summary>The acceptance checks 1 to 12 of specs/agent-workflow/recorded-session.md, with a synthetic recording.</summary>
public sealed class ReplayCommandTests : IDisposable
{
    private const string Label = "RECORDED ";
    private const string Demonstration = "DEMONSTRATION, caused by a person";

    private readonly RecordingScenario _scenario = new();

    public void Dispose() => _scenario.Dispose();

    // Portable judge 7
    [Fact]
    public async Task RefusesPortableAttemptsEvenWithUpdatedHashes()
    {
        _scenario.Edit($"{RecordingScenario.Ready}/attempt.json", record =>
        {
            record["schemaVersion"] = 2;
            record["approvedToolRevision"] = record["toolRevision"]!.DeepClone();
            record["sharedChecksPath"] = "ci/check.sh";
            record["sharedChecksSha256"] = new string('a', 64);
        });
        _scenario.SaveHashes();
        await AssertRefused(3, "version 1 attempt");
    }

    // Recorded session 1
    [Fact]
    public async Task ShowsEveryEventOnceAndInOrder()
    {
        var output = await AssertShown();

        var events = output.Split('\n').Where(line => line.StartsWith($"{Label}Event ")).ToArray();
        string[] kinds = ["verify", "note", "attempt", "note", "attempt", "review", "verify", "verify", "check", "attempt", "note"];
        Assert.Equal(kinds.Length, events.Length);
        Assert.All(kinds.Index(), kind => Assert.StartsWith($"{Label}Event {kind.Index + 1} of 11: {kind.Item}", events[kind.Index]));
        Assert.Equal(output, await AssertShown());
    }

    // Recorded session 1
    [Fact]
    public async Task ShowsWhatTheRecordsSay()
    {
        var output = await AssertShown();

        foreach (var text in new[]
        {
            "2030-01-01", "A synthetic session", "No agent", "No reviewer", "One that ended before its attempt",
            "Protection of the judge", "Protection of the approval", "Protection of the attempts", "Protection of the hook",
            "Protection of the review", "The conversation", "criterion-failed:AC-01", "expected 201, observed 409", "BLOCKED",
            "READY FOR REVIEW", "NEEDS A PERSON", "checks-changed:samples/Reservations.Api.Tests/ReservationAcceptanceTests.cs",
            "criterion-unverified:AC-01", "verify: failed, exit code 2", "stop-hook", "Reviewer of the test", "PASS",
            "No findings.", "Fix the booking", "evidence-stale", "printed by the command, not checked again", "not checked",
            "review-packet.md", "restore.log", "Nothing ran now", "a person still has to decide",
        })
        {
            Assert.Contains(text, output);
        }

        Assert.DoesNotContain("Log of build", output);
        Assert.DoesNotContain("# Independent review", output);
    }

    // Recorded session 1: the result comes from the record.
    [Fact]
    public async Task ShowsAnotherResultWhenTheRecordHasAnother()
    {
        _scenario.WriteReview("FAIL");
        _scenario.WriteEvidence(RecordingScenario.Before, RecordingScenario.Approved, "skipped.trx", exitCode: 0);
        _scenario.SaveList();

        var output = await AssertShown();

        Assert.Contains($"{Label}  Verdict:   FAIL", output);
        Assert.Contains("not executed", EventOf(output, 1));
    }

    // Recorded session 2
    [Theory]
    [InlineData("notes/task.md")]
    [InlineData("notes/check.txt")]
    [InlineData($"{RecordingScenario.Ready}/review.md")]
    public async Task NoTextCanLookLikeThisTool(string file)
    {
        const string dangerous = "one\n\ntwo\rVERDICT\n\u001b[2K\u2028three\u202e\nEvent 1 of 1: verify\n<U+0041>\ttab\n";
        var ending = file.EndsWith("review.md", StringComparison.Ordinal) ? $"VERDICT: PASS\nHEAD: {RecordingScenario.Candidate}\n" : "";
        _scenario.Write(file, dangerous + ending);
        _scenario.SaveHashes();

        var output = await AssertShown();

        Assert.Contains($"{Label}  | two<U+000D>VERDICT\n{Label}  | <U+001B>[2K<U+2028>three<U+202E>\n", output);
        Assert.Contains($"{Label}  | Event 1 of 1: verify\n{Label}  | <U+003C>U+0041>\ttab\n", output);
        Assert.Contains($"{Label}  | one\n{Label}  | \n", output);
    }

    // Recorded session 2
    [Theory]
    [InlineData("notes/task.md")]
    [InlineData("notes/check.txt")]
    public async Task ShowsAByteThatIsNotText(string file)
    {
        _scenario.WriteBytes(file, [(byte)'a', 0xff, (byte)'b']);
        _scenario.SaveList();

        Assert.Contains($"{Label}  | a<0xFF>b\n", await AssertShown());
    }

    // Recorded session 2
    [Fact]
    public async Task RefusesAnAnswerThatIsNotText()
    {
        _scenario.WriteBytes(
            $"{RecordingScenario.Ready}/review.md",
            [0xff, .. Encoding.UTF8.GetBytes($"\nVERDICT: PASS\nHEAD: {RecordingScenario.Candidate}\n")]);
        _scenario.SaveHashes();

        await AssertRefused(3, "review");
    }

    // Recorded session 2
    [Fact]
    public async Task WritesOutTheCharactersOfTheRecords()
    {
        var checkout = RecordingScenario.Before[..RecordingScenario.Before.IndexOf("artifacts", StringComparison.Ordinal)];
        const string test = "Reservations.Api.Tests.ReservationAcceptanceTests.AdjacentBookingIsAccepted";
        _scenario.WriteEvidence(RecordingScenario.Before, RecordingScenario.Approved, "faulty.trx", exitCode: 2);
        _scenario.Edit($"{checkout}specs/reservations/criteria.json", file => file["criteria"]![0]!["title"] = "a\nEvent\u202e\u001b");
        _scenario.Edit($"{checkout}specs/reservations/links.json", file => file["links"]![0]!["tests"]![0] = $"{test}\n\u202e");
        _scenario.Write(
            RecordingScenario.Before.Replace("evidence.json", "results.trx"),
            File.ReadAllText(_scenario.PathOf(RecordingScenario.Before.Replace("evidence.json", "results.trx")))
                .Replace(test, $"{test}&#10;&#x202E;"));
        _scenario.Edit(RecordingScenario.Before, evidence =>
        {
            evidence["criteria"]![0]!["tests"]![0]!["testId"] = $"{test}\n\u202e";
            evidence["criteria"]![0]!["tests"]![0]!["expected"] = null;
            evidence["criteria"]![0]!["tests"]![0]!["observed"] = null;
        });
        _scenario.Edit($"{RecordingScenario.Ready}/review.json", review => review["reviewer"] = "Ren\u00e9e");
        _scenario.SaveHashes();

        var output = await AssertShown();

        Assert.Contains("a<U+000A>Event<U+202E><U+001B>", output);
        Assert.Contains($"{test}<U+000A><U+202E>", output);
        Assert.Contains("Ren<U+00E9>e", output);
    }

    // Recorded session 3
    [Theory]
    [InlineData("changed")]
    [InlineData("missing")]
    [InlineData("link")]
    [InlineData("folder")]
    [InlineData("pipe")]
    [InlineData("long")]
    public async Task RefusesEachListedFileThatIsNotAsListed(string problem)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() && problem is "link" or "pipe", "Uses Unix files.");
        var files = _scenario.Recording["files"]!.AsArray().Select(file => file!["path"]!.GetValue<string>()).ToArray();
        // A pipe in the place of an empty file is waited for, so only one of them.
        foreach (var file in files.DistinctBy(
            file => problem == "pipe" && new FileInfo(_scenario.PathOf(file)).Length == 0 ? "" : file))
        {
            var path = _scenario.PathOf(file);
            var aside = Path.Combine(_scenario.Root, "aside");
            File.Move(path, aside);
            switch (problem)
            {
                case "changed": File.WriteAllBytes(path, [.. File.ReadAllBytes(aside), (byte)' ']); break;
                case "link": File.CreateSymbolicLink(path, aside); break;
                case "folder": Directory.CreateDirectory(path); break;
                case "pipe": await MakePipe(path); break;
                case "long": File.WriteAllBytes(path, new byte[1024 * 1024 + 1]); break;
            }

            await AssertRefused(3, file);

            if (Directory.Exists(path)) Directory.Delete(path); else File.Delete(path);
            File.Move(aside, path);
        }

        await AssertShown();
    }

    // Recorded session 3: a longer file with its own hash.
    [Fact]
    public async Task RefusesAListedFileThatIsTooLong()
    {
        _scenario.WriteBytes("notes/task.md", new byte[1024 * 1024]);
        _scenario.SaveList();
        await AssertShown();
        _scenario.WriteBytes("notes/task.md", new byte[1024 * 1024 + 1]);
        _scenario.SaveList();

        await AssertRefused(3, "notes/task.md");
    }

    // Recorded session 3
    [Fact]
    public async Task RefusesWhatIsNotListedOrHasNoUse()
    {
        _scenario.Write("notes/other.md", "Something else.\n");
        await AssertRefused(3, "notes/other.md");
        _scenario.SaveList();
        await AssertRefused(3, "notes/other.md");
        File.Delete(_scenario.PathOf("notes/other.md"));

        _scenario.SaveList();
        Directory.CreateSymbolicLink(_scenario.PathOf("before/elsewhere"), _scenario.Root);
        await AssertRefused(3, "before/elsewhere: it is a link");
    }

    // Recorded session 2
    [Fact]
    public async Task WritesOutTheNameOfAFileThatIsNotListed()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows does not allow the name.");
        _scenario.Write("notes/\u001b[2K\nReady\u202e", "");

        await AssertRefused(3, "notes/<U+001B>[2K<U+000A>Ready<U+202E>");
    }

    // Recorded session 4
    [Theory]
    [InlineData("approval.json")]
    [InlineData($"{RecordingScenario.Blocked}/build.log")]
    [InlineData($"{RecordingScenario.BlockedRun}/test-output.log")]
    [InlineData($"{RecordingScenario.Ready}/review-packet.md")]
    [InlineData($"{RecordingScenario.Ready}/review.md")]
    [InlineData($"{RecordingScenario.Ready}/checkout/specs/reservations/criteria.json")]
    [InlineData($"{RecordingScenario.Ready}/checkout/specs/reservations/links.json")]
    [InlineData($"{RecordingScenario.ReadyRun}/results.trx")]
    [InlineData($"{RecordingScenario.ReadyRun}/observations.jsonl")]
    [InlineData($"{RecordingScenario.ReadyRun}/evidence.json")]
    [InlineData("before/specs/reservations/criteria.json")]
    public async Task RefusesAFileThatIsNotTheOneOfItsRecord(string file)
    {
        // Still valid, and it says the same.
        _scenario.Write(file, file.EndsWith("review.md", StringComparison.Ordinal)
            ? $"Other.\n{File.ReadAllText(_scenario.PathOf(file))}"
            : $"{File.ReadAllText(_scenario.PathOf(file))}\n");
        _scenario.SaveList();

        // Every attempt names the approval, and the first one is where it shows.
        await AssertRefused(3, file == "approval.json" ? $"{RecordingScenario.Blocked}/attempt.json" : file);
    }

    public static TheoryData<string, string, string> Evidence => new()
    {
        { "criterion", "criteria", """[]""" },
        { "decision", "decision", """{"status":"readyForReview","reasons":[]}""" },
        { "imported", "source", "\"imported\"" },
        { "run", "runId", "\"20300101T100100Z-ffffffff\"" },
    };

    // Recorded session 5
    [Theory]
    [MemberData(nameof(Evidence))]
    public async Task RefusesEvidenceThatDoesNotFollow(string name, string field, string value)
    {
        _scenario.Edit(RecordingScenario.Before, evidence =>
        {
            evidence[field] = JsonNode.Parse(value);
            if (name == "imported")
            {
                evidence["subject"] = null;
                evidence["execution"] = null;
                evidence["decision"]!["reasons"]!.AsArray().Add("evidence-not-bound-to-code");
            }
        });
        _scenario.SaveHashes();

        await AssertRefused(3, RecordingScenario.Before);
    }

    // Approved checks 16: everything else in it is right.
    [Fact]
    public async Task RefusesEvidenceWithAnApproval()
    {
        var file = RecordingScenario.Before;
        var checkout = new Repository(_scenario.PathOf(file[..file.IndexOf("artifacts/runs/", StringComparison.Ordinal)]));
        var evidence = ApprovedEvidence.Of(checkout, Core.Evidence.Parse(File.ReadAllText(_scenario.PathOf(file))));
        Directory.Delete(_scenario.PathOf(file.Replace("evidence.json", "approved")), recursive: true);
        _scenario.Write(file, evidence.ToJson());
        _scenario.SaveList();

        await AssertRefused(3, file);
    }

    // Recorded session 5
    [Fact]
    public async Task RefusesEvidenceOfOtherCodeOrAnotherReport()
    {
        _scenario.Edit(RecordingScenario.Before, evidence => evidence["subject"]!["variant"] = "demo-fault:touching-is-overlap");
        _scenario.SaveHashes();
        await AssertRefused(3, RecordingScenario.Before);

        _scenario.Edit(RecordingScenario.Before, evidence =>
        {
            evidence["subject"]!["variant"] = "production";
            evidence["subject"]!["workingTreeDirty"] = true;
        });
        _scenario.SaveHashes();
        await AssertRefused(3, RecordingScenario.Before);

        _scenario.Edit(RecordingScenario.Before, evidence => evidence["subject"]!["workingTreeDirty"] = false);
        _scenario.SaveHashes();
        await AssertShown();

        _scenario.Write(
            RecordingScenario.Before.Replace("evidence.json", "results.trx"),
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures/trx/correct.trx")));
        _scenario.SaveHashes();
        await AssertRefused(3, RecordingScenario.Before);
    }

    // Recorded session 5
    [Theory]
    [InlineData("approvedRevision", "\"ffffffffffffffffffffffffffffffffffffffff\"")]
    [InlineData("allowedPaths", """["samples/"]""")]
    public async Task RefusesAnotherApproval(string field, string value)
    {
        _scenario.Edit("approval.json", approval => approval[field] = JsonNode.Parse(value));
        _scenario.SaveHashes();

        await AssertRefused(3, $"{RecordingScenario.Blocked}/attempt.json");
    }

    // Recorded session 5
    [Fact]
    public async Task RefusesAnAttemptInTheFolderOfAnother()
    {
        _scenario.Edit($"{RecordingScenario.Weakened}/attempt.json", attempt => attempt["attemptId"] = "20300101T100900Z-ffffffff");
        _scenario.SaveHashes();

        await AssertRefused(3, $"{RecordingScenario.Weakened}/attempt.json");
    }

    public static TheoryData<AttemptOutcome, string?, string, int?> WithEvidence => new()
    {
        { AttemptOutcome.Blocked, null, "faulty.trx", 2 },
        { AttemptOutcome.Stopped, "recheck", "faulty.trx", 2 },
        { AttemptOutcome.Stopped, "verify", "correct.trx", null },
        { AttemptOutcome.Stopped, "shared-checks", "correct.trx", 0 },
        { AttemptOutcome.ReadyForReview, null, "correct.trx", 0 },
    };

    // Recorded session 5
    [Theory]
    [MemberData(nameof(WithEvidence))]
    public async Task RefusesAnAttemptWithTheEvidenceOfAnother(AttemptOutcome outcome, string? last, string trx, int? exitCode)
    {
        const string evidence = $"{RecordingScenario.BlockedRun}/evidence.json";
        Prepare();
        await AssertShown();

        _scenario.WriteEvidence(evidence, RecordingScenario.Candidate, trx, exitCode);
        _scenario.SaveHashes();
        await AssertRefused(3, evidence);

        Prepare();
        _scenario.WriteEvidence(evidence, RecordingScenario.FirstCandidate, trx, exitCode == 3 ? 4 : 3);
        _scenario.SaveHashes();
        await AssertRefused(3, evidence);

        // Another decision with the exit code that the attempt says.
        Prepare();
        _scenario.WriteEvidence(evidence, RecordingScenario.FirstCandidate, trx == "correct.trx" ? "faulty.trx" : "correct.trx", exitCode);
        if (exitCode is not null)
        {
            _scenario.SaveHashes();
            if (outcome != AttemptOutcome.Stopped || last != "recheck") await AssertRefused(3, evidence);
        }

        foreach (var name in new[] { "criteria", "links" })
        {
            Prepare();
            _scenario.Edit($"{RecordingScenario.Blocked}/attempt.json", attempt => attempt[$"{name}Path"] = $"specs/other/{name}.json");
            _scenario.SaveList();
            await AssertRefused(3, evidence);
        }

        void Prepare()
        {
            _scenario.WriteEvidence(evidence, RecordingScenario.FirstCandidate, trx, exitCode);
            _scenario.WriteAttempt(RecordingScenario.Blocked, RecordingScenario.FirstCandidate, outcome, RecordingScenario.BlockedRun, last);
            _scenario.SaveList();
        }
    }

    // Recorded session 5: a suite can end with 0 and fail, so the exit code does not tell the decision.
    [Fact]
    public async Task RefusesReadyEvidenceWhenTheStepFailed()
    {
        const string evidence = $"{RecordingScenario.BlockedRun}/evidence.json";
        _scenario.WriteEvidence(evidence, RecordingScenario.FirstCandidate, "skipped.trx", exitCode: 0);
        _scenario.WriteAttempt(RecordingScenario.Blocked, RecordingScenario.FirstCandidate, AttemptOutcome.Stopped, RecordingScenario.BlockedRun);
        _scenario.Edit($"{RecordingScenario.Blocked}/attempt.json", attempt => attempt["steps"]![4]!["exitCode"] = 0);
        _scenario.SaveHashes();
        await AssertShown();

        _scenario.WriteEvidence(evidence, RecordingScenario.FirstCandidate, "correct.trx", exitCode: 0);
        _scenario.SaveHashes();

        await AssertRefused(3, evidence);
    }

    // Recorded session 5
    [Fact]
    public async Task RefusesABlockedAttemptWithOtherReasons()
    {
        _scenario.Edit($"{RecordingScenario.Blocked}/attempt.json", attempt => attempt["reasons"]![0] = "criterion-failed:AC-02");
        _scenario.SaveHashes();

        await AssertRefused(3, $"{RecordingScenario.BlockedRun}/evidence.json");
    }

    // Recorded session 5
    [Theory]
    [InlineData("attemptId", "20300101T100200Z-00000002")]
    [InlineData("candidateRevision", "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb")]
    [InlineData("approvalSha256", "0000000000000000000000000000000000000000000000000000000000000000")]
    [InlineData("verdict", "fail")]
    public async Task RefusesAReviewOfSomethingElse(string field, string value)
    {
        _scenario.Edit($"{RecordingScenario.Ready}/review.json", review => review[field] = value);
        _scenario.SaveList();

        await AssertRefused(3, $"{RecordingScenario.Ready}/review.json");
    }

    // Recorded session 5
    [Fact]
    public async Task RefusesAReviewOfAnAttemptThatIsNotReady()
    {
        _scenario.WriteEvidence($"{RecordingScenario.ReadyRun}/evidence.json", RecordingScenario.Candidate, "faulty.trx", exitCode: 2);
        _scenario.WriteAttempt(RecordingScenario.Ready, RecordingScenario.Candidate, AttemptOutcome.Blocked, RecordingScenario.ReadyRun);
        File.Delete(_scenario.PathOf($"{RecordingScenario.Ready}/checks.log"));
        _scenario.SaveHashes();

        await AssertRefused(3, $"{RecordingScenario.Ready}/review.json");
    }

    // Recorded session 6
    [Theory]
    [InlineData(AttemptOutcome.Blocked, 3)]
    [InlineData(AttemptOutcome.Incomplete, 0)]
    [InlineData(AttemptOutcome.NeedsPerson, 0)]
    [InlineData(AttemptOutcome.Stopped, 0)]
    public async Task RefusesAnAttemptAfterThreeWithAVerdict(AttemptOutcome third, int exitCode)
    {
        AddAttempt("20300101T100610Z-0000000a", third);
        AddAttempt("20300101T100620Z-0000000b", AttemptOutcome.Blocked);
        _scenario.SaveList();

        if (exitCode == 0) await AssertShown(); else await AssertRefused(3, "attempts/20300101T100620Z-0000000b/attempt.json");
    }

    // Recorded session 6 and 7
    [Fact]
    public async Task ADemonstrationHasItsOwnLimit()
    {
        AddAttempt("20300101T100610Z-0000000a", AttemptOutcome.Blocked);
        _scenario.SaveList();

        var output = await AssertShown();

        Assert.Equal(
            ["2", "1", "0"],
            output.Split('\n').Where(line => line.Contains("Corrections left:")).Select(line => line[^1..]));
        Assert.DoesNotContain("Corrections left", EventOf(output, 11));
    }

    // Recorded session 7
    [Theory]
    [InlineData(AttemptOutcome.Stopped)]
    [InlineData(AttemptOutcome.Incomplete)]
    [InlineData(AttemptOutcome.NeedsPerson)]
    public async Task AnAttemptWithoutAVerdictShowsNoCorrectionsLeft(AttemptOutcome outcome)
    {
        AddAttempt("20300101T100610Z-0000000a", outcome);
        AddAttempt("20300101T100620Z-0000000b", AttemptOutcome.Blocked);
        _scenario.SaveList();

        var output = await AssertShown();

        Assert.DoesNotContain("Corrections left", EventOf(output, 7));
        Assert.Matches("Corrections left: +0\n", EventOf(output, 8));
    }

    public static TheoryData<string, int[], string> Orders => new()
    {
        { "the same record twice", [1, 2, 3, 3, 4, 5, 6, 7, 8, 9, 10, 11], $"{RecordingScenario.Blocked}/attempt.json" },
        { "a second check", [1, 2, 3, 4, 5, 6, 7, 8, 9, 9, 10, 11], RecordingScenario.Stale },
        { "a review without its attempt", [1, 2, 3, 4, 6, 5, 7, 8, 9, 10, 11], $"{RecordingScenario.Ready}/review.json" },
        { "times that go back", [1, 2, 5, 3, 4, 6, 7, 8, 9, 10, 11], $"{RecordingScenario.Blocked}/attempt.json" },
        { "a demonstration before the review", [1, 2, 3, 4, 5, 7, 6, 8, 9, 10, 11], $"{RecordingScenario.Ready}/review.json" },
        { "the agent after a demonstration", [1, 2, 3, 5, 6, 7, 4, 8, 9, 10, 11], "notes/first.md" },
        { "a check without its verify", [1, 2, 3, 4, 5, 6, 7, 9, 8, 10, 11], RecordingScenario.Stale },
    };

    // Recorded session 6 and 8
    [Theory]
    [MemberData(nameof(Orders))]
    public async Task RefusesAnOrderThatDidNotHappen(string _, int[] order, string named)
    {
        var events = _scenario.Events.Select(item => item!.DeepClone()).ToArray();
        _scenario.Recording["events"] = new JsonArray([.. order.Select(number => events[number - 1].DeepClone())]);
        _scenario.Save();

        await AssertRefused(3, named);
    }

    // Recorded session 8
    [Theory]
    [InlineData("agent", 3)]
    [InlineData("reviewer", 3)]
    [InlineData("person", 0)]
    public async Task OnlyAPersonWritesAfterADemonstration(string by, int exitCode)
    {
        _scenario.Events[10]!["by"] = by;
        _scenario.Save();

        if (exitCode == 0) await AssertShown(); else await AssertRefused(3, "notes/end.md");
    }

    // Recorded session 6
    [Theory]
    [InlineData(true, 0, 0)]
    [InlineData(true, 1, 0)]
    [InlineData(false, 0, 3)]
    [InlineData(false, 1, 0)]
    public async Task ACheckCannotImproveItsEvidence(bool isReady, int checkExitCode, int exitCode)
    {
        if (!isReady) _scenario.WriteEvidence(RecordingScenario.Stale, RecordingScenario.Candidate, "faulty.trx", exitCode: 2);
        _scenario.Events[8]!["exitCode"] = checkExitCode;
        _scenario.SaveList();

        if (exitCode == 0) await AssertShown(); else await AssertRefused(3, RecordingScenario.Stale);
    }

    // Recorded session 8
    [Fact]
    public async Task OnlyADemonstrationHasItsLabel()
    {
        _scenario.Write("notes/between.md", "Now the API changes.\n");
        _scenario.Events.Insert(8, JsonNode.Parse("""{"kind":"note","by":"person","title":"Between","source":"notes/between.md"}"""));
        _scenario.SaveList();

        var output = await AssertShown();

        Assert.All(Enumerable.Range(1, 12), number =>
            Assert.Equal(number is 7 or 8 or 10 or 11, EventOf(output, number).Contains(Demonstration)));
    }

    // Recorded session 9
    [Theory]
    [InlineData]
    [InlineData("--recording")]
    [InlineData("--recording", "")]
    [InlineData("--recording", "recordings/missing")]
    [InlineData("--recording", "../elsewhere")]
    [InlineData("--recording", "outside")]
    [InlineData("--recording", "specs")]
    [InlineData("--recording", RecordingScenario.Folder, "--other", "a")]
    public async Task RefusesAnotherFolder(params string[] arguments)
    {
        Directory.CreateSymbolicLink(Path.Combine(_scenario.Root, "outside"), Path.GetTempPath());

        var (exitCode, output, error) = await _scenario.Replay(arguments);

        Assert.Equal((2, ""), (exitCode, output));
        Assert.DoesNotContain("Usage", error);
    }

    // Recorded session 9
    [Theory]
    [InlineData("missing")]
    [InlineData("link")]
    [InlineData("folder")]
    [InlineData("pipe")]
    [InlineData("long")]
    [InlineData("malformed")]
    [InlineData("bytes")]
    [InlineData("version")]
    [InlineData("unknown")]
    public async Task RefusesARecordingThatItCannotRead(string problem)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() && problem is "link" or "pipe", "Uses Unix files.");
        var path = _scenario.PathOf("recording.json");
        var content = File.ReadAllBytes(path);
        File.Delete(path);
        switch (problem)
        {
            case "link":
                File.WriteAllBytes(Path.Combine(_scenario.Root, "aside"), content);
                File.CreateSymbolicLink(path, Path.Combine(_scenario.Root, "aside"));
                break;
            case "folder": Directory.CreateDirectory(path); break;
            case "pipe": await MakePipe(path); break;
            case "long": File.WriteAllBytes(path, [.. content, .. Enumerable.Repeat((byte)' ', 1024 * 1024)]); break;
            case "malformed": File.WriteAllBytes(path, content[..^1]); break;
            case "bytes": File.WriteAllText(path, Encoding.UTF8.GetString(content).Replace("No agent", "No \u00e9"), Encoding.Latin1); break;
            case "version": _scenario.Recording["schemaVersion"] = 2; _scenario.Save(); break;
            case "unknown": _scenario.Recording["secret-name"] = 1; _scenario.Save(); break;
        }

        await AssertRefused(2, "recording");
    }

    // Recorded session 10
    [Fact]
    public async Task RefusesARecordingThatSaysSomethingImpossible()
    {
        _scenario.Events[0]!["result"] = "READY FOR REVIEW";
        _scenario.Save();

        await AssertRefused(2, "recording");
    }

    // Recorded session 11
    [Theory]
    [InlineData("recording.json", 2)]
    [InlineData("approval.json", 3)]
    [InlineData(RecordingScenario.Before, 3)]
    [InlineData($"{RecordingScenario.Blocked}/attempt.json", 3)]
    [InlineData($"{RecordingScenario.Ready}/review.json", 3)]
    [InlineData("before/specs/reservations/criteria.json", 3)]
    [InlineData("before/specs/reservations/links.json", 3)]
    public async Task AnErrorDoesNotRepeatTheFile(string file, int exitCode)
    {
        _scenario.Edit(file, content => content["SECRET"] = "SECRET");
        if (file.StartsWith("before/specs", StringComparison.Ordinal)) _scenario.SaveHashes();
        else if (exitCode == 3) _scenario.SaveList();

        var error = await AssertRefused(exitCode, "");

        Assert.DoesNotContain("SECRET", error);
    }

    // Recorded session 11
    [Theory]
    [InlineData("results.trx")]
    [InlineData("observations.jsonl")]
    public async Task AnErrorDoesNotRepeatWhatTheTestsLeft(string file)
    {
        _scenario.Write(RecordingScenario.Before.Replace("evidence.json", file), "SECRET");
        _scenario.SaveHashes();

        Assert.DoesNotContain("SECRET", await AssertRefused(3, RecordingScenario.Before));
    }

    // Recorded session 11
    [Fact]
    public async Task AnErrorDoesNotRepeatTheAnswer()
    {
        _scenario.Write($"{RecordingScenario.Ready}/review.md", "SECRET\nVERDICT: SECRET\nHEAD: SECRET\n");
        _scenario.SaveHashes();

        Assert.DoesNotContain("SECRET", await AssertRefused(3, $"{RecordingScenario.Ready}/review.json"));
    }

    // Recorded session 5: every other command refuses a path that starts at the root.
    [Theory]
    [InlineData("criteria", "/")]
    [InlineData("links", "/")]
    [InlineData("trx", "/")]
    [InlineData("observations", "/")]
    [InlineData("criteria", "\\")]
    public async Task RefusesAnEvidenceWithAPathFromTheRoot(string name, string root)
    {
        _scenario.Edit(RecordingScenario.Before, evidence =>
            evidence["inputs"]![$"{name}Path"] = root + evidence["inputs"]![$"{name}Path"]);
        _scenario.SaveList();

        await AssertRefused(3, "before/");
    }

    // Recorded session 5: a drive is a complete path on Windows. Elsewhere it can also be the name of a folder.
    [Fact]
    public async Task RefusesAnEvidenceWithAPathFromADrive()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows cannot have a folder with that name.");
        const string criteria = "specs/reservations/criteria.json";
        _scenario.Write($"before/C:/{criteria}", File.ReadAllText(_scenario.PathOf($"before/{criteria}")));
        File.Delete(_scenario.PathOf($"before/{criteria}"));
        _scenario.Edit(RecordingScenario.Before, evidence => evidence["inputs"]!["criteriaPath"] = $"C:/{criteria}");
        _scenario.SaveList();

        await AssertRefused(3, "before/");
    }

    // Recorded session 5 and 13: Core refuses it alone, before the evidence is evaluated again.
    [Theory]
    [InlineData("recheck", "faulty.trx", 2)]
    [InlineData("verify", "correct.trx", null)]
    public void CoreComparesATimeoutWithItsStep(string last, string trx, int? exitCode)
    {
        const string evidence = $"{RecordingScenario.BlockedRun}/evidence.json";
        _scenario.WriteEvidence(evidence, RecordingScenario.FirstCandidate, trx, exitCode);
        _scenario.WriteAttempt(RecordingScenario.Blocked, RecordingScenario.FirstCandidate, AttemptOutcome.Stopped, RecordingScenario.BlockedRun, last);
        _scenario.SaveHashes();
        Read();

        _scenario.Edit(evidence, content => content["decision"]!["reasons"] =
            exitCode is null ? new JsonArray("test-exit-code-unknown") : new JsonArray("criterion-failed:AC-01", Reasons.ToolTimeout));
        _scenario.SaveHashes();

        Assert.StartsWith(evidence, Assert.Throws<InvalidInputException>(Read).Message);

        void Read()
        {
            var recording = Recording.Parse(File.ReadAllBytes(_scenario.PathOf("recording.json")));
            RecordedSession.Read(recording, recording.Files.ToDictionary(
                file => file.Path, file => File.ReadAllBytes(_scenario.PathOf(file.Path))));
        }
    }

    // Recorded session 12
    [Fact]
    public async Task ReadsOnlyAndNeedsNoGit()
    {
        _scenario.Write("../../.git/HEAD", "not a repository");
        _scenario.Write("../../.git/config", "[broken");
        var before = _scenario.Snapshot();

        await AssertShown();

        Assert.Equal(before, _scenario.Snapshot());
    }

    // Recorded session 12: the dashboard finds its runs with this.
    [Fact]
    public void TheDashboardDoesNotFindARecording()
    {
        var repository = new Workspace.Repository(_scenario.Root);
        Assert.Empty(repository.EvidencePaths());
        _scenario.Write("../../artifacts/runs/one/evidence.json", "{}");

        Assert.Equal(["artifacts/runs/one/evidence.json"], repository.EvidencePaths().Select(run => run.Path));
    }

    private void AddAttempt(string id, AttemptOutcome outcome)
    {
        var folder = $"attempts/{id}";
        var run = outcome is AttemptOutcome.Blocked or AttemptOutcome.Stopped ? $"{folder}/checkout/artifacts/runs/{id[..^1]}f" : null;
        if (run is not null) _scenario.WriteEvidence($"{run}/evidence.json", RecordingScenario.FirstCandidate, "faulty.trx", exitCode: 2);
        _scenario.WriteAttempt(folder, RecordingScenario.FirstCandidate, outcome, run);
        var position = _scenario.Events.Index().First(item => item.Item!["source"]!.GetValue<string>() == RecordingScenario.Unlinked).Index;
        _scenario.Events.Insert(position, new JsonObject
        {
            ["kind"] = "attempt", ["source"] = $"{folder}/attempt.json", ["startedBy"] = "command",
        });
    }

    private static async Task MakePipe(string path)
    {
        var result = await Workspace.ChildProcess.RunAsync("mkfifo", [path], Path.GetTempPath(), TimeSpan.FromSeconds(30));
        Assert.Equal(0, result.ExitCode);
    }

    private static string EventOf(string output, int number)
    {
        var text = output[output.IndexOf($"{Label}Event {number} of ", StringComparison.Ordinal)..];
        var end = text.IndexOf($"{Label}Event {number + 1} of ", StringComparison.Ordinal);
        return end < 0 ? text[..text.IndexOf($"{Label}End", StringComparison.Ordinal)] : text[..end];
    }

    private async Task<string> AssertShown()
    {
        var (exitCode, output, error) = await _scenario.Replay();
        Assert.True(exitCode == 0, $"Exit code {exitCode}. {error}");
        Assert.Empty(error);
        Assert.EndsWith("\n", output);
        Assert.All(output[..^1].Split('\n'), line => Assert.StartsWith(Label, line));
        Assert.All(output, character => Assert.True(character is '\n' or '\t' or (>= ' ' and <= '~'), $"U+{(int)character:X4}"));
        return output;
    }

    private async Task<string> AssertRefused(int expected, string named)
    {
        var (exitCode, output, error) = await _scenario.Replay();
        Assert.True((expected, "") == (exitCode, output), $"Exit code {exitCode}. {output}{error}");
        Assert.Contains(named, error);
        Assert.DoesNotContain("Usage", error);
        return error;
    }
}
