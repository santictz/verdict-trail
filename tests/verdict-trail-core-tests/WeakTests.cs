using System.Text.Json;

namespace VerdictTrail.Core.Tests;

public sealed class WeakTests
{
    private static readonly Dictionary<string, string[]> Methods = new()
    {
        ["A"] = ["N.C.A", "N.C.Second"], ["B"] = ["N.C.B"], ["C"] = ["N.C.C"], ["D"] = ["N.C.D"], ["E"] = ["N.C.E"]
    };

    private static string Report(params object[] mutants) => JsonSerializer.Serialize(new
    {
        schemaVersion = "2",
        testFiles = new { suite = new { tests = new[] { "A", "B", "C", "D", "E", "Second", "Other" }
            .Select(id => new { id, name = id == "Other" ? "Other.N.C.A" : $"N.C.{id}(1)" }) } },
        files = new { source = new { source = "abc", mutants } }
    });

    private static object Change(string status, string covered = "", string killed = "", bool isStatic = false) => new
    {
        status, @static = isStatic, mutatorName = "Equality mutation", replacement = "x", statusReason = "any",
        location = new { start = new { line = 1, column = 1 }, end = new { line = 1, column = 2 } },
        coveredBy = covered.Select(c => c.ToString()), killedBy = killed.Select(c => c == 'S' ? "Second" : c == 'O' ? "Other" : c.ToString())
    };

    // Weak tests 5, 6, 13
    [Fact]
    public void SharedKillsExcludeWeakAndAbsentPeers()
    {
        var result = Measurement.Read(Report(Change("Killed","ABC","SBC"), Change("Killed","ABCD","BC"),
            Change("Killed","D","D",true), Change("Timeout","D"), Change("Killed","D","O"),
            Change("Timeout","D","O"), Change("Ignored"), Change("CompileError"), Change("NoCoverage")), Methods);
        Assert.Equal(["REVIEW","ok","ok","WEAK","not measured"], result.Criteria.Select(c => c.Result));
        Assert.Equal(new Strength("A","REVIEW",2,1), result.Criteria[0]);
        Assert.Equal(["Noticed","Noticed","Not measured","Out of time","Unnoticed","Unnoticed",
            "Excluded by the code","Not counted","Not run"], result.Faults.Select(f => f.Place));
    }

    [Fact]
    public void OnePeerIsNotEnough()
    {
        var result = Measurement.Read(Report(Change("Killed","AB","AB"), Change("Killed","AB","B")), Methods);
        Assert.Equal("ok", result.Criteria[0].Result);
    }

    // Weak tests 7
    [Theory]
    [InlineData("Killed","A","")]
    [InlineData("Killed","","A")]
    [InlineData("Survived","A","A")]
    [InlineData("Timeout","","")]
    [InlineData("Survived","","")]
    [InlineData("NoCoverage","A","")]
    [InlineData("NoCoverage","","B")]
    [InlineData("Killed","A","Z")]
    [InlineData("Unknown","A","")]
    public void InvalidFaultRejectsWholeReport(string status, string covered, string killed) =>
        Assert.Throws<InvalidInputException>(() => Measurement.Read(Report(Change("Survived","A"), Change(status,covered,killed)), Methods));

    // Weak tests 7, 16
    [Fact]
    public void EveryUsedReportNeedsAMeasurement()
    {
        var valid = Report(Change("Killed","A","A"));
        foreach (var invalid in new[]
        {
            valid.Replace("\"2\"", "2"),
            valid.Replace("\"column\":2", "\"column\":12"),
            valid.Replace("\"id\":\"B\"", "\"id\":\"A\""),
            valid.Replace("N.C.A(1)", "Other.N.C.A(1)"),
            valid.Replace("\"static\":false", "\"static\":1"),
            Report(Change("Killed","A","A",true)),
            Report(Change("NoCoverage"), Change("CompileError"), Change("Ignored")),
        })
        {
            Assert.NotEqual(valid, invalid);
            Assert.Throws<InvalidInputException>(() => Measurement.Read(invalid, Methods));
        }
        Assert.Throws<InvalidInputException>(() => Measurement.Read(
            Report(Change("Killed","A","A",true), Change("Survived","A")), Methods, excluded: new HashSet<string>()));
    }

    // Weak tests 6. Check the raw report before removing unlinked tests.
    [Fact]
    public void UnlinkedTestsCannotEarnCredit()
    {
        var raw = Report(Change("Killed","Z","O"), Change("Survived","Z"), Change("Killed","A","O"),
            Change("NoCoverage"), Change("Survived","B")).Replace("\"Z\"", "\"Other\"");
        var result = Measurement.Read(raw, Methods);
        Assert.Equal(["Not run","Not run","Unnoticed","Not run","Unnoticed"], result.Faults.Select(f => f.Place));
        Assert.Equal("WEAK", result.Criteria[0].Result);
    }

    // Weak tests 12
    [Fact]
    public void NUnitUsesTheExecutingClassForInheritedTests()
    {
        var raw = Report(Change("Killed","AB","B")).Replace("\"A\"", "\"N.Parent.M\"")
            .Replace("\"B\"", "\"N.Child.M\"").Replace("N.C.A(1)", "N.Parent.M").Replace("N.C.B(1)", "N.Parent.M");
        var result = Measurement.Read(raw, new() { ["parent"] = ["N.Parent.M"], ["child"] = ["N.Child.M"] }, true);
        Assert.Equal(["WEAK","ok"], result.Criteria.Select(c => c.Result));
    }

    // Weak tests 6. The schema does not use either list for these statuses.
    [Theory]
    [InlineData("Ignored")]
    [InlineData("CompileError")]
    public void UnusedCoverageIsNeverRead(string status)
    {
        var report = Report(Change("Survived","A"), Change(status,"Z","Z"));
        Assert.Equal("WEAK", Measurement.Read(report, Methods).Criteria[0].Result);
        Assert.Equal("WEAK", Measurement.Read(report.Replace("[\"Z\"]", "null"), Methods).Criteria[0].Result);
        Assert.Equal("WEAK", Measurement.Read(report.Replace("[\"Z\"]", "42"), Methods).Criteria[0].Result);
    }
}
