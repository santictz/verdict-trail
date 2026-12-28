using System.Text.RegularExpressions;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

/// <summary>NuGet tool 30: a path of an option that goes through a link whose target is not valid UTF-8.</summary>
public sealed partial class UnreadableOptionTests : IDisposable
{
    private const string Results = "obj/results.trx";

    private AttemptScenario? _scenario;

    public static TheoryData<string, string> Options => new()
    {
        { "evaluate", "--criteria" }, { "evaluate", "--links" }, { "evaluate", "--trx" }, { "evaluate", "--observations" },
        { "evaluate", "--summary-file" },
        { "verify", "--criteria" }, { "verify", "--links" }, { "verify", "--approval" }, { "verify", "--summary-file" },
        { "weak-tests", "--criteria" }, { "weak-tests", "--links" }, { "weak-tests", "--project" },
        { "check", "--evidence" },
        { "attempt", "--criteria" }, { "attempt", "--links" }, { "attempt", "--approval" }, { "attempt", "--bundle" },
        { "attempt", "--attempts" },
        { "stop-hook", "--criteria" }, { "stop-hook", "--links" }, { "stop-hook", "--approval" }, { "stop-hook", "--bundle" },
        { "stop-hook", "--attempts" },
        { "review-packet", "--approval" }, { "review-packet", "--attempts" },
        { "review-record", "--approval" }, { "review-record", "--attempts" }, { "review-record", "--answer" },
        { "guard", "--approval" }, { "guard", "--bundle" },
        { "replay", "--recording" },
    };

    public void Dispose() => _scenario?.Work.Dispose();

    [Theory]
    [MemberData(nameof(Options))]
    public async Task ItIsInvalidAndNothingRuns(string command, string option)
    {
        _scenario = await AttemptScenario.CreateAsync();
        var work = _scenario.Work;
        var candidate = await _scenario.AllowedCandidate();
        Directory.CreateDirectory(Path.Combine(work.Judge, "obj"));
        TestFiles.Copy(work.PathOf("report.trx"), Path.Combine(work.Judge, Results));
        // Ignored, so only the option leads to it.
        var link = await ChildProcess.RunAsync(
            "sh", ["-c", "ln -s \"$(printf 'a\\377b')\" obj/link"], work.Judge, TimeSpan.FromSeconds(30));
        Assert.Equal(0, link.ExitCode);
        string[] arguments = [.. Used(command, option).SelectMany(name => new[] { name, name == option ? Bad(name) : Good(name) })];

        if (command == "stop-hook")
        {
            // It always ends with 0, and its answer says what happened.
            Assert.Equal(0, await work.StopHook(work.Judge, """{"hook_event_name":"Stop"}""", _scenario.Tools, arguments));
        }
        else
        {
            Assert.Equal(2, await work.InJudge(_scenario.Tools, [command, .. arguments]));
        }

        Assert.Contains($"{option}: the path cannot be read.", work.Output + work.Error);
        Assert.Empty(_scenario.Calls);
        Assert.Empty(Directory.GetDirectories(_scenario.Attempts));
        Assert.False(Directory.Exists(Path.Combine(work.Judge, "artifacts")));

        string Bad(string name) =>
            Usage(command).Single(item => item.Option == name).IsAnyPath ? Path.Combine(work.Judge, "obj/link") : "obj/link";

        string Good(string name) => name switch
        {
            "--criteria" => _scenario.Criteria,
            "--links" => _scenario.Links,
            "--trx" => Results,
            "--approval" => work.Approval,
            "--bundle" => work.Bundle,
            "--attempts" => _scenario.Attempts,
            "--revision" => candidate,
            "--attempt" => "20261228T000000Z-0123abcd",
            "--reviewer" => "Reviewer",
            "--answer" => work.PathOf("answer.md"),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
        };
    }

    /// <summary>A new option with a path needs its case here.</summary>
    [Fact]
    public void EveryPathOfTheHelpHasItsCase()
    {
        var documented = UsageLines().SelectMany(line => PathOption().Matches(line.Value)
            .Select(option => $"{line.Groups[1].Value} {option.Groups[1].Value}"));

        Assert.Equal(documented.Order(StringComparer.Ordinal),
            Options.Select(row => $"{row.Data.Item1} {row.Data.Item2}").Order(StringComparer.Ordinal));
    }

    /// <summary>The options that the command needs, and the one of the case.</summary>
    private static string[] Used(string command, string option) =>
        [.. Usage(command).Where(item => !item.IsOptional || item.Option == option).Select(item => item.Option)];

    private static IEnumerable<(string Option, bool IsOptional, bool IsAnyPath)> Usage(string command) =>
        AnyOption().Matches(UsageLines().Single(line => line.Groups[1].Value == command).Value)
            .Select(option => (option.Groups[2].Value, option.Groups[1].Value == "[", option.Groups[3].Value.StartsWith("any ", StringComparison.Ordinal)));

    private static MatchCollection UsageLines()
    {
        using var output = new StringWriter();
        Assert.Equal(0, Application.RunAsync(["--help"], Path.GetTempPath(), output, TextWriter.Null).GetAwaiter().GetResult());
        return UsageLine().Matches(output.ToString());
    }

    [GeneratedRegex(@"^ *verdict-trail ([a-z-]+) --[a-z].*$", RegexOptions.Multiline)]
    private static partial Regex UsageLine();

    [GeneratedRegex("(--[a-z-]+) <(?:any )?(?:path|folder)>")]
    private static partial Regex PathOption();

    [GeneratedRegex(@"(\[?)(--[a-z-]+) <([^>]+)>")]
    private static partial Regex AnyOption();
}
