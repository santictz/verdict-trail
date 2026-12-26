using System.Text;
using System.Text.Json.Nodes;

namespace VerdictTrail.Core.Tests;

/// <summary>Approved checks 16, 18 and 20 of specs/agent-workflow/approved-checks.md.</summary>
public class ApprovedRunTests
{
    private const string Suite = "tests/api/Api.Tests.csproj";
    private const string Folder = "artifacts/runs/run-1/approved/";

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
        var hash = new string('b', 64);
        return new Evidence(
            "run-1",
            DateTimeOffset.UnixEpoch,
            EvidenceSource.Generated,
            new EvidenceSubject("c", WorkingTreeDirty: true, "t", EvidenceSubject.RealCode),
            new EvidenceExecution(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, "10", "1", Suite, SuiteAssemblySha256: null),
            new EvidenceInputs("1", "specs/criteria.json", "c", "specs/links.json", "l", "artifacts/runs/run-1/results.trx", "r", null, null, 0),
            [passed],
            new Decision(DecisionStatus.Blocked,
            [
                .. all.Where(difference => difference.Blocks).Select(difference => $"checks-changed:{difference.Path}"),
                "approved-checks:criterion-failed:AC-01", "approved-checks:test-process-exit-code:2",
            ]))
        {
            Approved = new ApprovedRun(
                new string('a', 40), hash, ["src/api/"], all, Suite,
                new EvidenceInputs("1", Folder + "criteria.json", "c", Folder + "links.json", "l", Folder + "results.trx", "r", null, null, 2),
                BuildFailed: false, [failed]),
        };
    }
}
