using System.Text;
using System.Text.Json.Nodes;

namespace VerdictTrail.Core.Tests;

/// <summary>Approved checks 16, 18 and 20 of specs/agent-workflow/approved-checks.md.</summary>
public class ApprovedRunTests
{
    private const string Suite = "tests/api/Api.Tests.csproj";
    private const string Folder = "artifacts/runs/run-1/approved/";
    private static readonly string Hash = new('b', 64);

    // Approved checks 16
    [Fact]
    public void EvidenceWithAnApprovalIsReadBackAsItWasWritten()
    {
        var evidence = Make();

        Assert.Equal(3, evidence.SchemaVersion);
        Assert.Equal(evidence.ToJson(), Evidence.Parse(evidence.ToJson()).ToJson());
        var refused = Assert.Throws<InvalidInputException>(() => Evidence.ParseWithoutApproval(evidence.ToJson()));
        Assert.Contains("schemaVersion 3", refused.Message);
        Assert.Equal(2, Evidence.ParseWithoutApproval((evidence with { Approved = null }).ToJson()).SchemaVersion);
    }

    // Approved checks 16
    [Fact]
    public void ANewTestBelongsToTheApprovedSuiteAlsoWhenTheCurrentOneIsAnother()
    {
        var evidence = Make();

        Evidence.Parse((evidence with { Execution = evidence.Execution! with { SuitePath = "other/Other.csproj" } }).ToJson());
    }

    /// <summary>A name, the field to change and its new value, or null to remove the field.</summary>
    public static TheoryData<string, string, string?> Impossible() => new()
    {
        { "version 3 without it", "approved", null },
        { "null", "approved", "null" },
        { "version 2 with it", "schemaVersion", "2" },
        { "a short revision", "approved.revision", "\"abc\"" },
        { "a hash in uppercase", "approved.approvalSha256", $"\"{new string('A', 64)}\"" },
        { "no allowed path", "approved.allowedPaths", "[]" },
        { "an allowed path that is not a folder", "approved.allowedPaths", """["src"]""" },
        { "an allowed path that opens the suite", "approved.allowedPaths", """["tests/"]""" },
        { "an allowed path that opens the specification", "approved.allowedPaths", """["SPECS/"]""" },
        { "an allowed path that opens the current suite", "execution.suitePath", "\"src/api/Tests.csproj\"" },
        { "an approved suite inside the code", "approved.suitePath", "\"src/api/Tests.csproj\"" },
        { "an unknown kind", "approved.differences.0.kind", "\"other\"" },
        { "an empty path", "approved.differences.0.path", "\"\"" },
        { "a path that is never printed", "approved.differences.0.path", """ "docs/\\u0061.md" """ },
        { "a repeated path", "approved.differences.1.path", "\"docs/a.md\"" },
        { "out of order", "approved.differences.0.path", "\"zeta.md\"" },
        { "a null difference", "approved.differences.0", "null" },
        { "a new test in another folder", "approved.differences.2.path", "\"tests/other/New.cs\"" },
        { "a new test in a build folder", "approved.differences.2.path", "\"tests/api/obj/New.cs\"" },
        { "a new test that is not C#", "approved.differences.2.path", "\"tests/api/New.txt\"" },
        { "a specification that is another file", "approved.differences.1.path", "\"specs/other.json\"" },
        { "criteria outside the run", "approved.inputs.criteriaPath", "\"specs/criteria.json\"" },
        { "links outside the run", "approved.inputs.linksPath", "\"specs/links.json\"" },
        { "a report outside the run", "approved.inputs.trxPath", "\"artifacts/results.trx\"" },
        { "a report without its hash", "approved.inputs.trxSha256", "null" },
        { "a suite that ended without a report", "approved.inputs.trxPath", "null" },
        { "a build that failed with results", "approved.buildFailed", "true" },
        { "no criteria", "approved.criteria", "[]" },
        { "a null criterion", "approved.criteria.0", "null" },
        { "a null test", "criteria.0.tests.0", "null" },
        { "another status of the decision", "decision.status", "\"readyForReview\"" },
        { "a reason less", "decision.reasons.1", null },
        { "a reason that changed", "decision.reasons.0", "\"checks-changed:docs/b.md\"" },
        { "a result that the reasons do not say", "approved.inputs.testExitCode", "0" },
        { "a suite path with a dot", "approved.suitePath", "\"./src/api/Tests.csproj\"" },
        { "a suite path that goes back", "approved.suitePath", "\"other/../src/api/Tests.csproj\"" },
        { "a current suite path with a dot", "execution.suitePath", "\"./src/api/Tests.csproj\"" },
        { "criteria with a dot", "inputs.criteriaPath", "\"./src/api/criteria.json\"" },
        { "links with an empty name", "inputs.linksPath", "\"specs//links.json\"" },
        { "a new specification", "approved.differences.1.kind", "\"new\"" },
        { "a new approved suite", "approved.differences.2", $$"""{"path":"{{Suite}}","kind":"new"}""" },
        { "a hash of the approved criteria", "approved.inputs.criteriaSha256", "\"c\"" },
        { "a hash of the approved links", "approved.inputs.linksSha256", "\"\"" },
        { "a hash of the approved report", "approved.inputs.trxSha256", $"\"{new string('A', 64)}\"" },
        { "a hash of the current criteria", "inputs.criteriaSha256", "\"c\"" },
        { "a current report outside the run", "inputs.trxPath", "\"artifacts/results.trx\"" },
        { "a current report without its hash", "inputs.trxSha256", "null" },
        { "no current criteria", "criteria", "[]" },
        { "a criterion that passed without tests", "criteria.0.tests", "[]" },
        { "a criterion that passed with a failed test", "criteria.0.tests.0.outcome", "\"failed\"" },
        { "a criterion that passed with an unlisted case", "criteria.0.unlistedCases", """["N.T.A(x: 1)"]""" },
        { "an approved criterion that failed with no failed test", "approved.criteria.0.tests.0.outcome", "\"passed\"" },
    };

    // Approved checks 16
    [Theory]
    [MemberData(nameof(Impossible))]
    public void WhatTheCommandCannotWriteIsRefused(string name, string field, string? value)
    {
        var root = JsonNode.Parse(Make().ToJson())!;
        var keys = field.Split('.');
        var parent = keys[..^1].Aggregate(root, (node, key) => int.TryParse(key, out var index) ? node[index]! : node[key]!);
        if (int.TryParse(keys[^1], out var last))
        {
            if (value is null) parent.AsArray().RemoveAt(last); else parent[last] = JsonNode.Parse(value);
        }
        else if (value is null)
        {
            parent.AsObject().Remove(keys[^1]);
        }
        else
        {
            parent[keys[^1]] = JsonNode.Parse(value);
        }

        Assert.True(Record.Exception(() => Evidence.Parse(root.ToJsonString())) is InvalidInputException, name);
    }

    // Approved checks 16
    [Fact]
    public void Version2DoesNotHaveTheFieldNotEvenNull()
    {
        var root = JsonNode.Parse((Make() with { Approved = null }).ToJson())!;
        Evidence.Parse(root.ToJsonString());

        root["approved"] = null;

        Assert.Throws<InvalidInputException>(() => Evidence.Parse(root.ToJsonString()));
    }

    // Approved checks 16
    [Theory]
    [InlineData("report")]
    [InlineData("observations")]
    [InlineData("exit code")]
    [InlineData("criteria")]
    public void ABuildThatFailedLeavesNothing(string left)
    {
        var evidence = Make();
        var none = evidence.Approved!.Inputs with { TrxPath = null, TrxSha256 = null, TestExitCode = null };
        var failed = evidence with
        {
            Approved = evidence.Approved with { BuildFailed = true, Criteria = [], Inputs = none },
            Decision = new Decision(DecisionStatus.Blocked, ["checks-changed:docs/a.md", "approved-checks:build-failed"]),
        };
        Evidence.Parse(failed.ToJson());

        var impossible = left switch
        {
            "report" => failed.Approved with { Inputs = none with { TrxPath = Folder + "results.trx", TrxSha256 = Hash } },
            "observations" => failed.Approved with { Inputs = none with { ObservationsPath = Folder + "observations.jsonl", ObservationsSha256 = Hash } },
            "exit code" => failed.Approved with { Inputs = none with { TestExitCode = 0 } },
            _ => failed.Approved with { Criteria = evidence.Approved.Criteria },
        };

        Assert.Throws<InvalidInputException>(() => Evidence.Parse((failed with { Approved = impossible }).ToJson()));
    }

    // Approved checks 16: only a suite out of time leaves no report, and then no test ran.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASuiteWithoutAReportFoundNoTest(bool isApproved)
    {
        CriterionResult[] missing =
            [new("AC-01", CriterionStatus.Unverified, [new LinkedTest("N.T.A", TestOutcome.Missing)])];
        string[] complete = ["criterion-unverified:AC-01", "no-tests-discovered", "test-exit-code-unknown", "tool-timeout"];
        string[] withoutTests = [.. complete.Where(reason => reason != "no-tests-discovered")];

        Evidence.Parse(OutOfTime(missing, complete).ToJson());
        Assert.Throws<InvalidInputException>(() => Evidence.Parse(OutOfTime(missing, withoutTests).ToJson()));
        Assert.Throws<InvalidInputException>(() => Evidence.Parse(OutOfTime(Make().Criteria, withoutTests[1..]).ToJson()));

        Evidence OutOfTime(IReadOnlyList<CriterionResult> criteria, string[] reasons)
        {
            var evidence = Make(new CheckDifference("docs/a.md", DifferenceKind.New));
            var approved = evidence.Approved!;
            string[] other = ["approved-checks:criterion-failed:AC-01", "approved-checks:test-process-exit-code:2"];
            return isApproved
                ? evidence with
                {
                    Approved = approved with { Criteria = criteria, Inputs = WithoutReport(approved.Inputs) },
                    Decision = new Decision(
                        DecisionStatus.Blocked, ["checks-changed:docs/a.md", .. reasons.Select(reason => $"approved-checks:{reason}")]),
                }
                : evidence with
                {
                    Criteria = criteria,
                    Inputs = WithoutReport(evidence.Inputs),
                    Decision = new Decision(DecisionStatus.Blocked, [.. reasons, "checks-changed:docs/a.md", .. other]),
                };
        }

        static EvidenceInputs WithoutReport(EvidenceInputs inputs) =>
            inputs with { TrxPath = null, TrxSha256 = null, TestExitCode = null };
    }

    // Approved checks 16
    [Fact]
    public void ImportedEvidenceCannotHaveIt()
    {
        var imported = Make() with { Source = EvidenceSource.Imported, Subject = null, Execution = null };

        Assert.Throws<InvalidInputException>(() => Evidence.Parse(imported.ToJson()));
    }

    // Approved checks 16: in the bytes a line feed goes before "!", and in the printed text after it.
    [Fact]
    public void DifferencesFollowTheBytesAndNotThePrintedText()
    {
        CheckDifference first = new(@"a\u000a", DifferenceKind.New);
        CheckDifference second = new("a!", DifferenceKind.New);

        Evidence.Parse(Make(first, second).ToJson());
        Assert.Throws<InvalidInputException>(() => Evidence.Parse(Make(second, first).ToJson()));
    }

    // Approved checks 16: the run needs these files in the approved revision, however their path is printed.
    [Theory]
    [InlineData("criteria")]
    [InlineData("links")]
    [InlineData("suite")]
    public void ANewFileCannotBeOneThatTheRunNeedsWhenItsPathIsEscaped(string file)
    {
        const string path = "tests/a\nb.json";
        var evidence = Make(new CheckDifference(PrintedPath.Of(Encoding.UTF8.GetBytes(path)), DifferenceKind.New));
        Evidence.Parse(evidence.ToJson());

        RequireRefused(file switch
        {
            "criteria" => evidence with { Inputs = evidence.Inputs with { CriteriaPath = path } },
            "links" => evidence with { Inputs = evidence.Inputs with { LinksPath = path } },
            _ => evidence with { Approved = evidence.Approved! with { SuitePath = path } },
        });
    }

    // Approved checks 16: such a change is always "changed", because a build or a system could read the path in another way.
    [Theory]
    [InlineData("specs/obj/links.json")]
    [InlineData("specs/a\nb.json")]
    public void ASpecificationWithoutAnOrdinaryPathNeverOnlyGrew(string path)
    {
        var evidence = Make(new CheckDifference(PrintedPath.Of(Encoding.UTF8.GetBytes(path)), DifferenceKind.Specification));

        RequireRefused(evidence with { Inputs = evidence.Inputs with { LinksPath = path } });
    }

    private static void RequireRefused(Evidence evidence)
    {
        var refused = Assert.Throws<InvalidInputException>(() => Evidence.Parse(evidence.ToJson()));
        Assert.Contains("cannot be of that kind", refused.Message);
    }

    // Approved checks 18
    [Theory]
    [InlineData("a\nb")]
    [InlineData(@"a\u000ab")]
    [InlineData("a\u202eb")]
    [InlineData("a\U000e0001b/ñandú/\ud83d\ude00")]
    public void APrintedPathGivesBackItsBytes(string path)
    {
        var bytes = Encoding.UTF8.GetBytes(path);

        Assert.Equal(bytes, PrintedPath.Read(PrintedPath.Of(bytes)));
        byte[] invalid = [.. bytes, 0xff, (byte)'x', 0xe2, 0x80];
        Assert.Equal(invalid, PrintedPath.Read(PrintedPath.Of(invalid)));
    }

    // Approved checks 18
    [Theory]
    [InlineData("a\nb")]
    [InlineData(@"a\")]
    [InlineData(@"a\n")]
    [InlineData(@"a\u00")]
    [InlineData(@"a\u000A")]
    [InlineData(@"a\u0061")]
    [InlineData(@"a\x61")]
    [InlineData(@"a\ud83d")]
    public void ATextThatIsNeverPrintedIsNotAPath(string printed) => Assert.Null(PrintedPath.Read(printed));

    private static Evidence Make(params CheckDifference[] differences)
    {
        CheckDifference[] all = differences.Length > 0
            ? differences
            :
            [
                new("docs/a.md", DifferenceKind.New),
                new("specs/links.json", DifferenceKind.Specification),
                new("tests/api/New.cs", DifferenceKind.NewTest),
            ];
        var passed = new CriterionResult("AC-01", CriterionStatus.Passed, [new LinkedTest("N.T.A", TestOutcome.Passed)]);
        var failed = new CriterionResult("AC-01", CriterionStatus.Failed, [new LinkedTest("N.T.A", TestOutcome.Failed, "m", "201", "409")]);
        return new Evidence(
            "run-1",
            DateTimeOffset.UnixEpoch,
            EvidenceSource.Generated,
            new EvidenceSubject(new string('c', 40), WorkingTreeDirty: true, Hash, EvidenceSubject.RealCode),
            new EvidenceExecution(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, "10", "1", Suite, SuiteAssemblySha256: null),
            new EvidenceInputs("1", "specs/criteria.json", Hash, "specs/links.json", Hash, "artifacts/runs/run-1/results.trx", Hash, null, null, 0),
            [passed],
            new Decision(DecisionStatus.Blocked,
            [
                .. all.Where(difference => difference.Blocks).Select(difference => $"checks-changed:{difference.Path}"),
                "approved-checks:criterion-failed:AC-01", "approved-checks:test-process-exit-code:2",
            ]))
        {
            Approved = new ApprovedRun(
                new string('a', 40), Hash, ["src/api/"], all, Suite,
                new EvidenceInputs("1", Folder + "criteria.json", Hash, Folder + "links.json", Hash, Folder + "results.trx", Hash, null, null, 2),
                BuildFailed: false, [failed]),
        };
    }
}
