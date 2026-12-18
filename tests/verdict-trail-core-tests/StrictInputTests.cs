namespace VerdictTrail.Core.Tests;

public class StrictInputTests
{
    private const string Criteria =
        """{"schemaVersion":1,"specVersion":"1","criteria":[{"id":"AC-01","title":"t","given":"g","when":"w","then":"t"}]}""";

    private const string Links =
        """{"schemaVersion":1,"specVersion":"1","suite":"s.csproj","links":[{"criterionId":"AC-01","tests":["N.T.A"]}]}""";

    private static readonly string Evidence = new Evidence(
        "run-1",
        DateTimeOffset.UnixEpoch,
        EvidenceSource.Imported,
        Subject: null,
        Execution: null,
        new EvidenceInputs("1", "criteria.json", "c", "links.json", "l", "r.trx", "t", null, null, 0),
        [new CriterionResult("AC-01", CriterionStatus.Passed, [new LinkedTest("N.T.A", TestOutcome.Passed)])],
        new Decision(DecisionStatus.Blocked, [Reasons.NotBoundToCode])).ToJson().ReplaceLineEndings("").Replace("  ", "").Replace("\": ", "\":");

    /// <summary>Each row is one defect, applied to every versioned file.</summary>
    public static TheoryData<string, string> Defects => new()
    {
        { "{\"schemaVersion\"", "{\"unknown\":1,\"schemaVersion\"" },
        { "{\"schemaVersion\"", "{/* comment */\"schemaVersion\"" },
        { "{\"schemaVersion\"", "{\"SchemaVersion\"" },
        { "{\"schemaVersion\":", "{\"schemaVersion\":9" },
        { "\"specVersion\":\"1\"", "\"specVersion\":null" },
        { "\"specVersion\":\"1\"", "\"specVersion\":1" },
        { "\"specVersion\":\"1\"", "\"specVersion\":\"1\",\"specVersion\":\"1\"" },
        { "\"specVersion\":\"1\",", "" },
        { "]}", "],}" },
    };

    [Fact]
    public void AcceptsTheFilesBeforeAddingDefects()
    {
        Assert.NotNull(Specification.Parse(Criteria, Links));
        Assert.NotNull(Core.Evidence.Parse(Evidence));
    }

    [Theory]
    [MemberData(nameof(Defects))]
    public void RejectsDefectsInEveryVersionedFile(string original, string defect)
    {
        Assert.Throws<InvalidInputException>(() => Specification.Parse(Damage(Criteria), Links));
        Assert.Throws<InvalidInputException>(() => Specification.Parse(Criteria, Damage(Links)));
        Assert.Throws<InvalidInputException>(() => Core.Evidence.Parse(Damage(Evidence)));

        string Damage(string json)
        {
            Assert.Contains(original, json);
            return json.Replace(original, defect);
        }
    }

    [Theory]
    [InlineData("\"imported\"", "1")]
    [InlineData("\"imported\"", "\"trusted\"")]
    public void RejectsUnknownEnumValuesInEvidence(string original, string defect) =>
        Assert.Throws<InvalidInputException>(() => Core.Evidence.Parse(Evidence.Replace(original, defect)));

    [Theory]
    [InlineData("""{"testId":"A","expected":"1","observed":"1","extra":1}""")]
    [InlineData("""{"testId":"A","expected":"1","observed":"1",}""")]
    [InlineData("""{"testId":"A","expected":"1","expected":"1","observed":"1"}""")]
    [InlineData("""{"testId":null,"expected":"1","observed":"1"}""")]
    [InlineData("""[{"testId":"A","expected":"1","observed":"1"}]""")]
    public void RejectsMalformedObservations(string line) =>
        Assert.Throws<InvalidInputException>(() => ObservationsReader.Read(line));
}
