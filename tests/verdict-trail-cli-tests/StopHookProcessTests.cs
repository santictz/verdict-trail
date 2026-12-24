using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using VerdictTrail.Core;

namespace VerdictTrail.Cli.Tests;

/// <summary>
/// The built program, started as Claude Code does. It says that it was built from the approved revision of the scenario,
/// because a copy of it has that commit in the place of its own.
/// </summary>
public sealed class StopHookProcessTests : IAsyncLifetime
{
    private AttemptScenario _scenario = null!;

    public async ValueTask InitializeAsync() => _scenario = await AttemptScenario.CreateAsync();

    public ValueTask DisposeAsync()
    {
        _scenario?.Dispose();
        return ValueTask.CompletedTask;
    }

    // Corrections 14
    [Fact]
    public async Task AHookThatIsTerminatedLeavesTheAttemptIncompleteAndTheNextOneIsNotAffected()
    {
        var candidate = await _scenario.AllowedCandidate();
        var program = CopyProgram();
        _scenario.During("build", "echo $PPID > \"$here/building.new\"; mv \"$here/building.new\" \"$here/building\"; sleep 20");
        using (var hook = Start(program))
        {
            var building = _scenario.Work.PathOf("building");
            for (var wait = 0; !File.Exists(building) && !hook.HasExited && wait < 300; wait++)
            {
                await Task.Delay(100, TestContext.Current.CancellationToken);
            }

            Assert.True(
                File.Exists(building),
                hook.HasExited ? await hook.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken) : "The build did not start.");
            var verifier = (await File.ReadAllTextAsync(building, TestContext.Current.CancellationToken)).Trim();
            using (var kill = Process.Start("kill", ["-TERM", verifier])) await kill.WaitForExitAsync(TestContext.Current.CancellationToken);
            await hook.WaitForExitAsync(TestContext.Current.CancellationToken);

            // Not 2, which would make the agent continue.
            Assert.Equal(1, hook.ExitCode);
            Assert.Empty(await hook.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken));
        }

        Assert.Equal(AttemptOutcome.Incomplete, _scenario.Record.Outcome);

        _scenario.During("build", "");
        using var next = Start(program);
        var answer = await next.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        await next.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, next.ExitCode);
        Assert.StartsWith("{\"systemMessage\":", answer);
        Assert.Contains("ready for review", answer);
        Assert.Equal([AttemptOutcome.Incomplete, AttemptOutcome.ReadyForReview], _scenario.Records.Select(record => record.Outcome));
        Assert.All(_scenario.Records, record => Assert.Equal(candidate, record.CandidateRevision));
    }

    private Process Start(string program)
    {
        var start = new ProcessStartInfo("sh",
        [
            "-c",
            $"cd '{_scenario.Work.Judge}' && '{program}' stop-hook --criteria {_scenario.Criteria} --links {_scenario.Links} "
                + $"--approval '{_scenario.Work.Approval}' --bundle '{_scenario.Work.Bundle}' --attempts '{_scenario.Attempts}' || exit 1",
        ])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        };
        // Where the copy of the bundle that an interruption leaves is deleted with the rest.
        start.Environment["TMPDIR"] = _scenario.Work.PathOf("");
        start.Environment["DOTNET_ROOT"] = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", ".."));
        var hook = Process.Start(start)!;
        hook.StandardInput.Write("""{"hook_event_name":"Stop"}""");
        hook.StandardInput.Close();
        return hook;
    }

    private string CopyProgram()
    {
        var revision = AttemptTools.Installed.Revision;
        Assert.SkipWhen(revision is null, "This build does not say from which commit it was made.");
        var folder = Directory.CreateDirectory(_scenario.Work.PathOf("program")).FullName;
        foreach (var file in new DirectoryInfo(AppContext.BaseDirectory).GetFiles("verdict-trail*"))
        {
            TestFiles.Copy(file.FullName, Path.Combine(folder, file.Name));
        }

        // A process looks for "dotnet" next to its own program first.
        TestFiles.Copy(_scenario.Work.PathOf("dotnet"), Path.Combine(folder, "dotnet"));
        var library = Path.Combine(folder, "verdict-trail.dll");
        var content = File.ReadAllBytes(library);
        var place = content.AsSpan().IndexOf(Encoding.UTF8.GetBytes(revision!));
        Assert.True(place > 0);
        Encoding.UTF8.GetBytes(_scenario.Work.Approved).CopyTo(content, place);
        File.WriteAllBytes(library, content);
        return Path.Combine(folder, "verdict-trail");
    }
}
