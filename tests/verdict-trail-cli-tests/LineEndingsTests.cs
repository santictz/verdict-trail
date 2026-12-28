using System.Text;
using static VerdictTrail.Cli.Tests.ApprovedChecksScenario;

namespace VerdictTrail.Cli.Tests;

/// <summary>What Git for Windows does to every file of a clone, on any system.</summary>
public sealed class LineEndingsTests
{
    private const string Test = Suite + "LinesTests.cs";

    private static Task<ApprovedChecksScenario> CreateAsync(string approved = "one\ntwo\nthree\n") =>
        ApprovedChecksScenario.CreateAsync((Test, approved), (AcceptanceTests, "strict\nin two lines\n"));

    private static void Convert(string root)
    {
        foreach (var file in Directory.GetFiles(root, "*", SearchOption.AllDirectories)
            .Where(file => !file.StartsWith(Path.Combine(root, ".git") + Path.DirectorySeparatorChar, StringComparison.Ordinal)))
        {
            File.WriteAllText(file, File.ReadAllText(file).Replace("\n", "\r\n"));
        }
    }

    // Approved checks 21
    [Fact]
    public async Task ACloneThatGitConvertedHasNoChanges()
    {
        using var scenario = await CreateAsync();
        Convert(scenario.Root);

        Assert.Equal(0, await scenario.Verify());

        Assert.Empty(scenario.Reasons);
        Assert.Empty(scenario.Differences);
        Assert.Equal("one\r\ntwo\r\nthree\r\n", File.ReadAllText(scenario.Seen(1, Test)));
        Assert.Equal("one\ntwo\nthree\n", File.ReadAllText(scenario.Seen(2, Test)));
        Assert.Equal(0, await scenario.Check());
    }

    // Approved checks 21
    [Theory]
    [InlineData("one\ntwo\nthree\n", "one\r\ntwo\nthree\r\n")]
    [InlineData("one\ntwo\nthree\n", "one\r\ntwo\r\r\nthree\r\n")]
    [InlineData("one\ntwo\nthree\n", "one\r\ntwo\r\nthree\r\n\r")]
    [InlineData("one\ntwo\nthree\n", "one\r\nTWO\r\nthree\r\n")]
    [InlineData("one\ntwo\nthree\n", "one\r\ntwo\r\nthree\r\n\r\n")]
    [InlineData("one\r\ntwo\n", "one\r\ntwo\r\n")]
    [InlineData("one\0\ntwo\n", "one\0\r\ntwo\r\n")]
    [InlineData("one\r\ntwo\r\n", "one\ntwo\n")]
    public async Task AnyOtherDifferenceIsAChange(string approved, string disk)
    {
        using var scenario = await CreateAsync(approved);
        scenario.Write(Test, disk);

        Assert.Equal(1, await scenario.Verify());

        Assert.Equal([$"checks-changed:{Test}"], scenario.Reasons);
        Assert.Equal(approved, File.ReadAllText(scenario.Seen(2, Test)));
    }

    // Approved checks 21: the approved tests still find the defect, and the edit is reported.
    [Fact]
    public async Task AConvertedTestWithAnEditIsAChange()
    {
        using var scenario = await CreateAsync();
        scenario.Write(Rule, "defect");
        scenario.Write(AcceptanceTests, "edited\nin two lines\n");
        Convert(scenario.Root);

        Assert.Equal(1, await scenario.Verify());

        Assert.Contains($"checks-changed:{AcceptanceTests}", scenario.Reasons);
        Assert.Contains("approved-checks:criterion-failed:AC-01", scenario.Reasons);
        Assert.Single(scenario.Differences);
    }

    // Portable judge 8: these settings are in the commit, so the checkout of the candidate has CRLF too.
    [Fact]
    public async Task ACandidateThatAsksForConvertedFilesKeepsItsEvidence()
    {
        using var scenario = await PortableJudgeTests.Create((".gitattributes", "specs/**/*.json text eol=crlf\n"));
        var candidate = await scenario.AllowedCandidate();

        Assert.Equal(0, await scenario.Run(candidate));

        Assert.Contains("\r\n", File.ReadAllText(Path.Combine(scenario.Checkout, scenario.Criteria)));
    }

    // Portable judge 8
    [Fact]
    public async Task AJudgeThatGitConvertedGivesTheSameResults()
    {
        using var scenario = await PortableJudgeTests.Create();
        await scenario.Work.Git(scenario.Work.Judge, "config", "core.autocrlf", "true");
        await scenario.Work.Git(scenario.Work.Judge, "rm", "-r", "--quiet", "--cached", ".");
        await scenario.Work.Git(scenario.Work.Judge, "reset", "--quiet", "--hard");
        var script = Path.Combine(scenario.Work.Judge, PortableJudgeTests.Script);
        var converted = File.ReadAllText(script);
        Assert.Contains("\r\n", converted);
        var candidate = await scenario.AllowedCandidate();

        Assert.Equal(0, await PortableJudgeTests.Guard(scenario, candidate));
        Assert.Equal(0, await scenario.Run(candidate));

        var approved = System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(converted.Replace("\r\n", "\n")));
        Assert.Equal(System.Convert.ToHexStringLower(approved), scenario.Record.SharedChecksSha256);
    }
}
