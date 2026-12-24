using System.Text;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

public class ChildProcessTests
{
    private static readonly TimeSpan Enough = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task ReportsTheExitCode()
    {
        var result = await ChildProcess.RunAsync("git", ["not-a-command"], Path.GetTempPath(), Enough);

        Assert.Equal(1, result.ExitCode);
        Assert.False(result.TimedOut);
        Assert.NotEmpty(result.Error);
    }

    [Fact]
    public async Task StopsAProcessThatRunsOutOfTime()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Uses the Unix sleep command.");

        var result = await ChildProcess.RunAsync("sleep", ["30"], Path.GetTempPath(), TimeSpan.FromMilliseconds(200));

        Assert.True(result.TimedOut);
    }

    [Fact]
    public async Task DoesNotWaitForWhatTheProcessLeftRunning()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Uses the Unix sleep command.");
        var clock = System.Diagnostics.Stopwatch.StartNew();

        var result = await ChildProcess.RunAsync(
            "sh", ["-c", "echo started; sleep 30 &"], Path.GetTempPath(), TimeSpan.FromSeconds(1));

        Assert.True(result.TimedOut);
        Assert.Equal("started\n", Encoding.UTF8.GetString(result.Output));
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(15), $"It took {clock.Elapsed}.");
    }

    [Fact]
    public async Task SetsAndRemovesVariablesInTheChildOnly()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Uses the Unix env command.");
        Assert.NotNull(Environment.GetEnvironmentVariable("PATH"));

        var result = await ChildProcess.RunAsync(
            "/usr/bin/env", [], Path.GetTempPath(), Enough,
            new Dictionary<string, string?> { ["PATH"] = null, ["VERDICT_TRAIL_TEST"] = "on" });

        var lines = Encoding.UTF8.GetString(result.Output).Split('\n');
        Assert.Contains("VERDICT_TRAIL_TEST=on", lines);
        Assert.DoesNotContain(lines, line => line.StartsWith("PATH=", StringComparison.Ordinal));
        Assert.Null(Environment.GetEnvironmentVariable("VERDICT_TRAIL_TEST"));
    }

    [Fact]
    public async Task ReportsAProgramThatCannotStart() =>
        await Assert.ThrowsAsync<ToolException>(
            () => ChildProcess.RunAsync("verdict-trail-does-not-exist", [], Path.GetTempPath(), Enough));
}
