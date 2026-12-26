using System.Text;

namespace VerdictTrail.Core.Tests;

/// <summary>Test frameworks 3, 4, 5 and 16 of specs/verify/test-frameworks.md, on reports that each framework wrote.</summary>
public class TestNamesTests
{
    private static readonly string[] SameInAll =
    [
        "N.Child.Inherited", "N.First.Same", "N.First.Skipped", "N.OtherChild.Inherited", "N.Outer+Inner.Same", "N.Second.Same",
    ];

    /// <summary>The report, the two cases, the arguments of the generic method and the name that its author chose.</summary>
    public static TheoryData<string, string, string, string, string> Reports() => new()
    {
        { "xunit3-mtp", """N.First.Cases(text: "a b", number: 1)""", "N.First.Cases(text: null, number: 2)", "<Int32>(value: 1)", "My name" },
        { "xunit3-method", """N.First.Cases(text: "a b", number: 1)""", "N.First.Cases(text: null, number: 2)", "<Int32>(value: 1)", "My name" },
        { "xunit2-vstest", """N.First.Cases(text: "a b", number: 1)""", "N.First.Cases(text: null, number: 2)", "<Int32>(value: 1)", "My name" },
        { "nunit-mtp", """N.First.Cases("a b",1)""", "N.First.Cases(null,2)", "<Int32>(1)", "My name" },
        { "nunit-vstest", """N.First.Cases("a b",1)""", "N.First.Cases(null,2)", "<Int32>(1)", "N.First.My name" },
        { "mstest-mtp", """N.First.Cases ("a b",1)""", "N.First.Cases (null,2)", " (1)", "My name" },
        { "mstest-vstest", """N.First.Cases ("a b",1)""", "N.First.Cases (null,2)", " (1)", "My name" },
        { "tunit-mtp", "N.First.Cases(a b, 1)", "N.First.Cases(null, 2)", "<int>(1)", "My name" },
    };

    // Test frameworks 3
    [Theory]
    [MemberData(nameof(Reports))]
    public void EachFrameworkGivesOneNameForEachTest(string report, string first, string second, string generic, string chosen)
    {
        var results = ReadFixture(report).Where(result => !result.TestId.StartsWith("N.Instances", StringComparison.Ordinal)
            && !result.Method!.StartsWith("N.Chosen", StringComparison.Ordinal)).ToArray();

        string[] expected = [.. SameInAll, first, second, $"N.First.Generic{generic}", $"N.Second.Generic{generic}", chosen];
        Assert.Equal(expected.Order(StringComparer.Ordinal), results.Select(result => result.TestId).Order(StringComparer.Ordinal));
        Assert.Equal(TestOutcome.NotExecuted, Assert.Single(results, result => result.TestId == "N.First.Skipped").Outcome);
        Assert.Equal([first, second], results.Where(result => result.Method == "N.First.Cases").Select(result => result.TestId));
        Assert.Equal($"N.Second.Generic{generic}", Assert.Single(results, result => result.Method == "N.Second.Generic").TestId);
        Assert.Equal(
            report == "nunit-vstest" ? "N.First.My name" : "N.First.Named",
            Assert.Single(results, result => result.TestId == chosen).Method);
    }

    // Test frameworks 3
    [Fact]
    public void AGenericTestThatWasDeletedIsNotTheOneOfAnotherClass()
    {
        var results = ReadFixture("nunit-mtp").Where(result => result.Method != "N.First.Generic").ToArray();

        Assert.Equal(CriterionStatus.Unverified, StatusOf(results, "\"N.First.Generic<Int32>(1)\""));
        Assert.Equal(CriterionStatus.Passed, StatusOf(results, "\"N.Second.Generic<Int32>(1)\""));
    }

    // Test frameworks 3
    [Theory]
    [InlineData("nunit-mtp", "N.Instances(1).Plain", "N.Instances(2).Plain")]
    [InlineData("nunit-vstest", "N.Instances(1).Plain", "N.Instances(2).Plain")]
    [InlineData("tunit-mtp", "N.Instances.Plain", "N.Instances.Plain")]
    public void AClassWithArgumentsKeepsTheNameThatTheFrameworkGives(string report, params string[] expected) =>
        Assert.Equal(expected, ReadFixture(report).Select(result => result.TestId)
            .Where(name => name.StartsWith("N.Instances", StringComparison.Ordinal)).Order(StringComparer.Ordinal));

    // Test frameworks 4
    [Fact]
    public void NUnitOnVsTestHidesTheMethodOfSomeChosenNames()
    {
        var results = ReadFixture("nunit-vstest").Where(result => result.Method!.StartsWith("N.Chosen", StringComparison.Ordinal));

        Assert.Equal(
            [
                ("N.Chosen.(edge)", "N.Chosen.(edge)"), ("N.Chosen.Cases (extra)", "N.Chosen.Cases"), ("N.Chosen.Cases(1)", "N.Chosen.Cases"),
                ("N.Chosen.Cases(2)", "N.Chosen.Cases"), ("N.Chosen.Extra", "N.Chosen.Extra"),
            ],
            results.Select(result => (result.TestId, result.Method!)).Order());
    }

    // Test frameworks 4: the last row is the limit that the contract explains.
    [Theory]
    [InlineData("nunit-mtp", "Extra", CriterionStatus.Unverified)]
    [InlineData("nunit-vstest", "N.Chosen.Cases (extra)", CriterionStatus.Unverified)]
    [InlineData("nunit-vstest", "N.Chosen.Extra", CriterionStatus.Passed)]
    public void ACaseThatIsNotInTheLinksIsSeenIfTheReportSaysItsMethod(string report, string extra, CriterionStatus expected)
    {
        var results = ReadFixture(report)
            .Where(result => result.TestId == extra || result.TestId is "N.Chosen.Cases(1)" or "N.Chosen.Cases(2)").ToArray();

        Assert.Equal(3, results.Length);
        Assert.Equal(expected, StatusOf(results, """{"name":"N.Chosen.Cases","cases":["N.Chosen.Cases(1)","N.Chosen.Cases(2)"]}"""));
    }

    // Test frameworks 5
    [Theory]
    [InlineData("""<UnitTest id="1"><TestMethod name="Same" /></UnitTest>""")]
    [InlineData("""<UnitTest id="1"><TestMethod className="" name="Same" /></UnitTest>""")]
    [InlineData("""<UnitTest id="1"><TestMethod className="N.First" /></UnitTest>""")]
    [InlineData("""<UnitTest id="1"><TestMethod className="N.First" name="" /></UnitTest>""")]
    [InlineData("""<UnitTest id="1" />""")]
    [InlineData("""<UnitTest id="2"><TestMethod className="N.First" name="Same" /></UnitTest>""")]
    [InlineData("""<UnitTest><TestMethod className="N.First" name="Same" /></UnitTest>""", "")]
    [InlineData("""<UnitTest id=""><TestMethod className="N.First" name="Same" /></UnitTest>""", "testId=\"\"")]
    public void AnIncompleteDefinitionIsNoDefinition(string definition, string id = "testId=\"1\"")
    {
        var result = Assert.Single(Read($"""<UnitTestResult {id} testName="Same" outcome="Passed" />""", definition));

        Assert.Equal(("Same", null), (result.TestId, result.Method));
    }

    // Test frameworks 5
    [Fact]
    public void AResultWithOthersInsideIsRefused()
    {
        const string inner = """<UnitTestResult testName="N.First.Cases(1)" outcome="Failed" />""";

        var refused = Assert.Throws<InvalidInputException>(() => Read(
            $"""<UnitTestResult testName="N.First.Cases" outcome="Passed"><InnerResults>{inner}</InnerResults></UnitTestResult>""", ""));

        Assert.Contains("InnerResults", refused.Message);
    }

    private static CriterionStatus StatusOf(IReadOnlyList<TestResult> results, string test)
    {
        var specification = Specification.Parse(
            """{"schemaVersion":1,"specVersion":"1","criteria":[{"id":"AC-01","title":"t","given":"g","when":"w","then":"t"}]}""",
            $$"""{"schemaVersion":1,"specVersion":"1","suite":"s.csproj","links":[{"criterionId":"AC-01","tests":[{{test}}]}]}""");
        return Assert.Single(CriterionEvaluator.Evaluate(specification, results, new Dictionary<string, Observation>())).Status;
    }

    private static IReadOnlyList<TestResult> Read(string results, string definitions) => TrxReader.Read(new MemoryStream(Encoding.UTF8.GetBytes(
        $"""
        <TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
          <Results>{results}</Results><TestDefinitions>{definitions}</TestDefinitions>
        </TestRun>
        """)));

    private static IReadOnlyList<TestResult> ReadFixture(string name)
    {
        using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "fixtures", $"{name}.trx"));
        return TrxReader.Read(stream);
    }
}
