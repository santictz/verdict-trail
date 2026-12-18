namespace VerdictTrail.Core.Tests;

public class SpecificationTests
{
    private const string Criteria = """
        {"schemaVersion":1,"specVersion":"1.0","criteria":[
          {"id":"AC-01","title":"t","given":"g","when":"w","then":"t"},
          {"id":"AC-02","title":"t","given":"g","when":"w","then":"t"}]}
        """;

    [Fact]
    public void ReadsCriteriaAndLinks()
    {
        var specification = Specification.Parse(Criteria, Links("""{"criterionId":"AC-01","tests":["N.T.A"]}"""));

        Assert.Equal("1.0", specification.SpecVersion);
        Assert.Equal("suite.csproj", specification.Suite);
        Assert.Equal(["AC-01", "AC-02"], specification.Criteria.Select(criterion => criterion.Id));
        Assert.Equal([new TestLink("N.T.A")], specification.TestsFor("AC-01"));
        Assert.Empty(specification.TestsFor("AC-02"));
    }

    [Fact]
    public void RejectsDuplicateCriterionIds() =>
        AssertInvalid(Criteria.Replace("AC-02", "AC-01"), Links(""), "AC-01");

    [Fact]
    public void RejectsLinkToUnknownCriterion() =>
        AssertInvalid(Criteria, Links("""{"criterionId":"AC-99","tests":["N.T.A"]}"""), "AC-99");

    [Fact]
    public void RejectsTwoLinksForTheSameCriterion() =>
        AssertInvalid(
            Criteria,
            Links("""{"criterionId":"AC-01","tests":["N.T.A"]},{"criterionId":"AC-01","tests":["N.T.B"]}"""),
            "AC-01");

    [Fact]
    public void RejectsSpecVersionMismatch() =>
        AssertInvalid(Criteria.Replace("\"1.0\"", "\"2.0\""), Links(""), "specVersion");

    [Fact]
    public void RejectsEmptyTestList() =>
        AssertInvalid(Criteria, Links("""{"criterionId":"AC-01","tests":[]}"""), "AC-01");

    [Fact]
    public void RejectsDuplicatedTestInALink() =>
        AssertInvalid(Criteria, Links("""{"criterionId":"AC-01","tests":["N.T.A","N.T.A"]}"""), "N.T.A");

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("""{"schemaVersion":2,"specVersion":"1.0","criteria":[]}""")]
    [InlineData("""{"schemaVersion":1,"specVersion":"1.0"}""")]
    [InlineData("""{"schemaVersion":1,"specVersion":"1.0","criteria":[]}""")]
    [InlineData("""{"schemaVersion":1,"specVersion":"1.0","criteria":[null]}""")]
    public void RejectsMalformedCriteria(string criteria) => AssertInvalid(criteria, Links(""), "criteria");

    private static string Links(string links) =>
        $$"""{"schemaVersion":1,"specVersion":"1.0","suite":"suite.csproj","links":[{{links}}]}""";

    private static void AssertInvalid(string criteria, string links, string expectedInMessage)
    {
        var exception = Assert.Throws<InvalidInputException>(() => Specification.Parse(criteria, links));
        Assert.Contains(expectedInMessage, exception.Message);
    }
}
