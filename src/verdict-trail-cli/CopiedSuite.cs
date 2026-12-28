using System.Text;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

internal sealed record SuiteRun(TestReport Report, string Assembly, string Platform);

internal sealed class CopiedSuite(Repository repository, AttemptTools tools)
{
    /// <returns>Null when the code does not compile with these tests.</returns>
    /// <param name="folder">Where the logs and the results are kept.</param>
    public async Task<SuiteRun?> RunSuiteAsync(SuiteCopy copy, string suite, string folder)
    {
        var project = Path.Combine(copy.Code, suite);
        var restore = await StepAsync("restore.log", "restore", project);
        if (restore.ExitCode != 0)
        {
            throw Failed("restore", restore, "restore.log");
        }

        var build = await StepAsync("build.log", "build", "--no-restore", project);
        if (build.TimedOut)
        {
            throw Failed("build", build, "build.log");
        }

        if (build.ExitCode != 0)
        {
            return null;
        }

        var assembly = await TestSuite.FindAssemblyAsync(project, arguments => QueryAsync(copy, arguments));
        var command = TestSuite.CommandFor(project, assembly, copy.Code, copy.Results);
        var test = await StepAsync("test-output.log", command.Arguments);
        foreach (var name in new[] { "results.trx", "observations.jsonl" }) copy.Keep(name, folder);
        var report = new TestReport(Find("results.trx"), Find("observations.jsonl"), test.ExitCode, test.TimedOut);
        return report.Trx is not null || report.TimedOut
            ? new SuiteRun(report, assembly, command.Platform)
            : throw command.WithoutReport(report.ExitCode, Relative("test-output.log"));

        async Task<ProcessResult> StepAsync(string log, params string[] arguments)
        {
            var result = await ChildProcess.RunAsync(
                tools.Dotnet, arguments, copy.Code, tools.CommandTimeout,
                Verifier.SuiteEnvironment(new Dictionary<string, string?>(), copy.Results, demoFault: null));
            await File.WriteAllBytesAsync(Path.Combine(folder, log), [.. result.Output, .. result.Error]);
            return result;
        }

        ToolException Failed(string step, ProcessResult result, string log) => new(
            $"'dotnet {step}' {(result.TimedOut ? "did not finish in time" : $"failed with exit code {result.ExitCode}")}. See {Relative(log)}.");

        SourceFile? Find(string name) => repository.TryRead(Relative(name)).OrStop(Relative(name));

        string Relative(string name) => repository.ToRelative(Path.Combine(folder, name));
    }

    public async Task<string> QueryAsync(SuiteCopy copy, params string[] arguments)
    {
        var result = await ChildProcess.RunAsync(tools.Dotnet, arguments, copy.Code, tools.CommandTimeout, Verifier.WithoutBuildServers);
        return result.ExitCode == 0
            ? Encoding.UTF8.GetString(result.Output).Trim()
            : throw new ToolException($"'dotnet {arguments[0]}' failed.");
    }

}
