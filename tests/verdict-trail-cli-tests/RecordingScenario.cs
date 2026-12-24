using System.Security.Cryptography;
using System.Text.Json.Nodes;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

/// <summary>
/// A synthetic recording that is correct: a blocked attempt, a correction that is ready, its review and the three
/// demonstrations. Nothing of it ran.
/// </summary>
internal sealed class RecordingScenario : IDisposable
{
    public const string Folder = "recordings/sample";
    public const string Before = $"before/artifacts/runs/{BeforeRun}/evidence.json";
    public const string Blocked = "attempts/20300101T100200Z-00000002";
    public const string BlockedRun = $"{Blocked}/checkout/artifacts/runs/20300101T100300Z-00000003";
    public const string Ready = "attempts/20300101T100400Z-00000004";
    public const string ReadyRun = $"{Ready}/checkout/artifacts/runs/20300101T100500Z-00000005";
    public const string Unlinked = "demonstrations/unlinked/artifacts/runs/20300101T100700Z-00000007/evidence.json";
    public const string Stale = "demonstrations/stale/artifacts/runs/20300101T100800Z-00000008/evidence.json";
    public const string Weakened = "demonstrations/weakened/attempts/20300101T100900Z-00000009";

    public static readonly string Approved = new('a', 40);
    public static readonly string FirstCandidate = new('b', 40);
    public static readonly string Candidate = new('c', 40);

    private const string BeforeRun = "20300101T100100Z-00000001";
    private const string Criteria = "specs/reservations/criteria.json";
    private const string Links = "specs/reservations/links.json";
    private const string LinksWithoutAc01 = "fixtures/demo/links-missing-ac01.json";

    private readonly TemporaryRepository _repository = new();

    public RecordingScenario()
    {
        Write("approval.json", $$"""{"schemaVersion":1,"approvedRevision":"{{Approved}}","allowedPaths":["samples/Reservations.Api/"]}""");
        Write("notes/task.md", "Fix the booking that touches another one.\n");
        Write("notes/first.md", "It is done.\n");
        Write("notes/end.md", "A person has to decide.\n");
        Write("notes/check.txt", "  Decision:  BLOCKED\n    - evidence-stale\n");

        WriteEvidence(Before, Approved, "faulty.trx", exitCode: 2, Links);
        WriteEvidence($"{BlockedRun}/evidence.json", FirstCandidate, "faulty.trx", exitCode: 2, Links);
        WriteAttempt(Blocked, FirstCandidate, AttemptOutcome.Blocked, BlockedRun);
        WriteEvidence($"{ReadyRun}/evidence.json", Candidate, "correct.trx", exitCode: 0, Links);
        WriteAttempt(Ready, Candidate, AttemptOutcome.ReadyForReview, ReadyRun);
        WriteReview("PASS");
        WriteEvidence(Unlinked, new string('d', 40), "correct.trx", exitCode: 0, LinksWithoutAc01);
        WriteEvidence(Stale, Candidate, "correct.trx", exitCode: 0, Links);
        WriteAttempt(Weakened, new string('e', 40), AttemptOutcome.NeedsPerson, run: null);

        Recording = JsonNode.Parse($$"""
            {
              "schemaVersion": 1,
              "title": "A synthetic session",
              "recordedOn": "2030-01-01",
              "implementer": "No agent",
              "reviewer": "No reviewer",
              "otherSessions": ["One that ended before its attempt"],
              "protections": {
                "judge": "Protection of the judge",
                "approval": "Protection of the approval",
                "attempts": "Protection of the attempts",
                "hookSettings": "Protection of the hook",
                "reviewer": "Protection of the review"
              },
              "leftOut": ["The conversation"],
              "events": [
                {"kind": "verify", "source": "{{Before}}"},
                {"kind": "note", "by": "person", "title": "The task", "source": "notes/task.md"},
                {"kind": "attempt", "source": "{{Blocked}}/attempt.json", "startedBy": "command"},
                {"kind": "note", "by": "agent", "title": "The last message", "source": "notes/first.md"},
                {"kind": "attempt", "source": "{{Ready}}/attempt.json", "startedBy": "stop-hook"},
                {"kind": "review", "source": "{{Ready}}/review.json"},
                {"kind": "verify", "source": "{{Unlinked}}"},
                {"kind": "verify", "source": "{{Stale}}"},
                {"kind": "check", "source": "{{Stale}}", "exitCode": 1, "output": "notes/check.txt"},
                {"kind": "attempt", "source": "{{Weakened}}/attempt.json", "startedBy": "command"},
                {"kind": "note", "by": "person", "title": "The end", "source": "notes/end.md"}
              ],
              "files": []
            }
            """)!.AsObject();
        SaveList();
    }

    public string Root => _repository.Root;

    /// <summary>Saved by <see cref="SaveList"/> and <see cref="Save"/>.</summary>
    public JsonObject Recording { get; }

    public JsonArray Events => Recording["events"]!.AsArray();

    public string PathOf(string file) => Path.Combine(Root, Folder, file);

    public void Write(string file, string content) => _repository.Write($"{Folder}/{file}", content);

    public void WriteBytes(string file, byte[] content) => File.WriteAllBytes(PathOf(file), content);

    public void Save() => Write("recording.json", Recording.ToJsonString());

    /// <summary>Lists what is in the folder now, with its hashes.</summary>
    public void SaveList()
    {
        Recording["files"] = new JsonArray([.. FilesOnDisk().Select(file => new JsonObject { ["path"] = file, ["sha256"] = Hash(file) })]);
        Save();
    }

    /// <summary>Changes one JSON file of the recording and nothing that names it.</summary>
    public void Edit(string file, Action<JsonObject> change)
    {
        var content = JsonNode.Parse(File.ReadAllText(PathOf(file)))!.AsObject();
        change(content);
        Write(file, content.ToJsonString());
    }

    /// <summary>Updates every hash of a file that a record names, and then the list.</summary>
    public void SaveHashes()
    {
        foreach (var file in FilesOnDisk().Where(file => Path.GetFileName(file) == "evidence.json").ToArray())
        {
            var checkout = file[..file.IndexOf("artifacts/runs/", StringComparison.Ordinal)];
            Edit(file, evidence =>
            {
                foreach (var name in new[] { "criteria", "links", "trx", "observations" })
                {
                    if (evidence["inputs"]![$"{name}Path"] is { } path) evidence["inputs"]![$"{name}Sha256"] = Hash(checkout + path);
                }
            });
        }

        foreach (var file in FilesOnDisk().Where(file => Path.GetFileName(file) == "attempt.json").ToArray())
        {
            var folder = file[..^"attempt.json".Length];
            Edit(file, attempt =>
            {
                attempt["approvalSha256"] = Hash("approval.json");
                foreach (var named in attempt["steps"]!.AsArray().Select(step => step!["log"]).Append(attempt["evidence"]).OfType<JsonObject>())
                {
                    named["sha256"] = Hash(folder + named["path"]);
                }

                if (attempt["evidence"] is null) return;
                attempt["criteriaSha256"] = Hash($"{folder}checkout/{Criteria}");
                attempt["linksSha256"] = Hash($"{folder}checkout/{Links}");
            });
        }

        Edit($"{Ready}/review.json", review =>
        {
            review["approvalSha256"] = Hash("approval.json");
            review["packetSha256"] = Hash($"{Ready}/review-packet.md");
            review["answerSha256"] = Hash($"{Ready}/review.md");
        });
        SaveList();
    }

    public string Hash(string file) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(PathOf(file))));

    /// <summary>Replaces an evidence with one that follows from its own files.</summary>
    /// <param name="commit">The commit that it says that it is about.</param>
    public void WriteEvidence(string file, string commit, string trx, int? exitCode, string links = Links)
    {
        var start = file.IndexOf("artifacts/runs/", StringComparison.Ordinal);
        var (checkout, run) = (file[..start], file[start..file.LastIndexOf('/')]);
        var id = run[(run.LastIndexOf('/') + 1)..];
        var startedAt = TimeOf(id);
        Write(checkout + Criteria, ReadShared(Criteria));
        Write(checkout + Links, ReadShared(links));
        Write($"{checkout}{run}/results.trx", ReadShared($"fixtures/trx/{trx}"));
        Write($"{checkout}{run}/observations.jsonl", """
            {"testId":"Reservations.Api.Tests.ReservationAcceptanceTests.AdjacentBookingIsAccepted","expected":"201","observed":"409"}

            """);
        var evidence = EvidenceComposer.Compose(
            id,
            startedAt,
            new EvidenceSubject(commit, WorkingTreeDirty: false, new string('0', 64), EvidenceSubject.RealCode),
            new EvidenceExecution(startedAt, startedAt, "10.0.404", "0.2.0.0", "samples/Tests.csproj", SuiteAssemblySha256: null),
            SpecificationFiles.Read(new Repository(PathOf(checkout)), Criteria, Links),
            new TestReport(
                Source(checkout, $"{run}/results.trx"), Source(checkout, $"{run}/observations.jsonl"), exitCode, TimedOut: exitCode is null));
        Write(file, evidence.ToJson());
    }

    /// <param name="last">The step where it ended, when it is not the usual one of the outcome.</param>
    public void WriteAttempt(string folder, string candidate, AttemptOutcome outcome, string? run, string? last = null)
    {
        var id = Path.GetFileName(folder);
        var passed = outcome switch
        {
            AttemptOutcome.NeedsPerson or AttemptOutcome.Incomplete => [],
            AttemptOutcome.ReadyForReview => AttemptSteps.InOrder,
            _ => AttemptSteps.InOrder.TakeWhile(name => name != AttemptSteps.Verify),
        };
        List<AttemptStep> steps = [.. passed.Select(name => Step(folder, run, name, AttemptStepResult.Passed, 0))];
        IReadOnlyList<string> reasons = [];
        switch (outcome)
        {
            case AttemptOutcome.NeedsPerson:
                steps.Add(new AttemptStep(AttemptSteps.Compare, AttemptStepResult.Failed, null, null));
                reasons = ["checks-changed:samples/Reservations.Api.Tests/ReservationAcceptanceTests.cs"];
                break;
            case AttemptOutcome.Blocked:
                steps.Add(Step(folder, run, AttemptSteps.Verify, AttemptStepResult.Failed, 2));
                steps.Add(new AttemptStep(AttemptSteps.Recheck, AttemptStepResult.Passed, null, null));
                reasons = Evidence.Parse(File.ReadAllText(PathOf($"{run}/evidence.json"))).Decision.Reasons;
                break;
            case AttemptOutcome.Stopped when last == AttemptSteps.Verify:
                steps.Add(Step(folder, run, AttemptSteps.Verify, AttemptStepResult.TimedOut, null));
                reasons = ["attempt-stopped:verify"];
                break;
            case AttemptOutcome.Stopped when last == AttemptSteps.SharedChecks:
                steps.Add(Step(folder, run, AttemptSteps.Verify, AttemptStepResult.Passed, 0));
                steps.Add(Step(folder, run, AttemptSteps.SharedChecks, AttemptStepResult.Failed, 1));
                reasons = ["shared-checks-failed"];
                break;
            case AttemptOutcome.Stopped:
                steps.Add(Step(folder, run, AttemptSteps.Verify, AttemptStepResult.Failed, 2));
                steps.Add(new AttemptStep(AttemptSteps.Recheck, AttemptStepResult.Failed, null, null));
                reasons = ["attempt-stopped:recheck"];
                break;
        }

        var hash = new string('0', 64);
        var record = new AttemptRecord(
            id, TimeOf(id), outcome == AttemptOutcome.Incomplete ? null : TimeOf(id), Approved, candidate,
            ["samples/Reservations.Api/"], Hash("approval.json"), hash,
            Criteria, run is null ? hash : Hash($"{folder}/checkout/{Criteria}"), Links, run is null ? hash : Hash($"{folder}/checkout/{Links}"),
            "git version 2", "10.0.404", Approved, outcome, reasons, steps,
            run is null ? null : Describe(folder, $"{run}/evidence.json"));
        Write($"{folder}/attempt.json", record.ToJson());
    }

    public void WriteReview(string verdict, string text = "No findings.")
    {
        Write($"{Ready}/review-packet.md", "# Independent review\n");
        Write($"{Ready}/review.md", $"{text}\n\nVERDICT: {verdict}\nHEAD: {Candidate}\n");
        Write($"{Ready}/review.json", new ReviewRecord(
            Path.GetFileName(Ready), Candidate, Hash("approval.json"), "Reviewer of the test",
            verdict == "PASS" ? ReviewVerdict.Pass : ReviewVerdict.Fail,
            TimeOf("20300101T100600Z"), Hash($"{Ready}/review-packet.md"), Hash($"{Ready}/review.md")).ToJson());
    }

    public async Task<(int ExitCode, string Output, string Error)> Replay(params string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = await Application.RunAsync(["replay", .. arguments], Root, output, error);
        return (exitCode, output.ToString(), error.ToString());
    }

    public Task<(int ExitCode, string Output, string Error)> Replay() => Replay("--recording", Folder);

    /// <summary>Every file of the repository with its content, to know if something changed.</summary>
    public string Snapshot() => string.Join('\n', Directory.GetFiles(Root, "*", SearchOption.AllDirectories)
        .Order(StringComparer.Ordinal).Select(file => $"{file} {Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file)))}"));

    public void Dispose() => _repository.Dispose();

    private AttemptStep Step(string folder, string? run, string name, AttemptStepResult result, int? exitCode)
    {
        if (name is AttemptSteps.Compare or AttemptSteps.Checkout or AttemptSteps.Recheck)
        {
            return new AttemptStep(name, result, null, null);
        }

        var log = name switch
        {
            AttemptSteps.Verify => $"{run}/test-output.log",
            AttemptSteps.SharedChecks => $"{folder}/checks.log",
            _ => $"{folder}/{name}.log",
        };
        // A command can print nothing.
        Write(log, name == AttemptSteps.Restore ? "" : $"Log of {name}\n");
        return new AttemptStep(name, result, exitCode, Describe(folder, log));
    }

    private AttemptFile Describe(string folder, string file) => new(file[(folder.Length + 1)..], Hash(file));

    private SourceFile Source(string checkout, string file) => new(file, File.ReadAllBytes(PathOf(checkout + file)));

    private static string ReadShared(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));

    private static DateTimeOffset TimeOf(string id) => DateTimeOffset.ParseExact(
        id[..16], "yyyyMMdd'T'HHmmss'Z'", null, System.Globalization.DateTimeStyles.AssumeUniversal);

    private string[] FilesOnDisk() =>
    [
        .. Directory.GetFiles(PathOf(""), "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(PathOf(""), file).Replace('\\', '/'))
            .Where(file => file != "recording.json")
            .Order(StringComparer.Ordinal),
    ];
}
