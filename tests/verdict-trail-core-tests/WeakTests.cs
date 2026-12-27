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
}
