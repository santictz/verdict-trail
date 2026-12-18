using System.Text.Json;

namespace VerdictTrail.Core.Tests;

public class EvidenceTests
{
    [Fact]
    public void SerializesWithTheDocumentedShape()
    {
        var evidence = new Evidence(
            "run-1",
            new DateTimeOffset(2030, 1, 2, 3, 4, 5, TimeSpan.Zero),
            EvidenceSource.Imported,
            Subject: null,
            Execution: null,
            new EvidenceInputs("1.0", "criteria.json", "c", "links.json", "l", "r.trx", "t", ObservationsPath: null, ObservationsSha256: null, TestExitCode: null),
            [new CriterionResult("AC-01", CriterionStatus.Failed, [new LinkedTest("N.T.A", TestOutcome.Failed, "<b>", "201", "409")])],
            new Decision(DecisionStatus.Blocked, ["criterion-failed:AC-01"]));

        var json = evidence.ToJson();
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.Equal(2, root.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("imported", root.GetProperty("source").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("subject").ValueKind);
        Assert.Equal(JsonValueKind.Null, root.GetProperty("inputs").GetProperty("testExitCode").ValueKind);
        var test = root.GetProperty("criteria")[0].GetProperty("tests")[0];
        Assert.Equal("failed", test.GetProperty("outcome").GetString());
        Assert.Equal("201", test.GetProperty("expected").GetString());
        Assert.Equal("409", test.GetProperty("observed").GetString());
        Assert.Equal("blocked", root.GetProperty("decision").GetProperty("status").GetString());
        Assert.DoesNotContain("<b>", json);
        Assert.Equal(json, Evidence.Parse(json).ToJson());
    }
}
