using System.Security.Cryptography;
using System.Text;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

internal sealed record VerifiedRun(RunDirectory Directory, TestReport Report, Evidence Evidence);

/// <summary>Runs the linked suite and turns what it left behind into evidence about the current code.</summary>
internal static class Verifier
{
    private static readonly TimeSpan SuiteTimeout = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan QueryTimeout = TimeSpan.FromMinutes(1);

    /// <param name="demoFault">Fault to activate in the test process only, or null to run the real code.</param>
    public static async Task<VerifiedRun> RunAsync(
        Repository repository, SpecificationFiles files, string? demoFault = null)
    {
        var suite = repository.Resolve(files.Specification.Suite);
        if (!File.Exists(suite))
        {
            throw new InvalidInputException($"Suite '{files.Specification.Suite}' does not exist.");
        }

        var code = await CodeState.ReadAsync(repository);
        var sdkVersion = await DotnetAsync(repository, "--version");
        var assemblyPath = await DotnetAsync(repository, "msbuild", suite, "-getProperty:TargetPath");
        var run = RunDirectory.Create(repository);

        var startedAt = DateTimeOffset.UtcNow;
        var process = await ChildProcess.RunAsync(
            "dotnet",
            [
                "test",
                "--project", suite,
                "--results-directory", run.FullPath,
                "--report-xunit-trx",
                "--report-xunit-trx-filename", "results.trx",
            ],
            repository.Root,
            SuiteTimeout,
            new Dictionary<string, string?>
            {
                ["VERDICT_TRAIL_OBSERVATIONS_DIR"] = run.FullPath,
                ["VERDICT_TRAIL_DEMO_FAULT"] = demoFault,

                // Build servers would outlive the run and keep its output streams open.
                ["MSBUILDDISABLENODEREUSE"] = "1",
                ["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0",
                ["UseSharedCompilation"] = "false",
            });
        var finishedAt = DateTimeOffset.UtcNow;
        await File.WriteAllBytesAsync(run.File("test-output.log"), [.. process.Output, .. process.Error]);

        var report = new TestReport(
            ReadIfExists(repository, run.File("results.trx")),
            ReadIfExists(repository, run.File("observations.jsonl")),
            process.ExitCode,
            process.TimedOut);
        if (report.Trx is null && !report.TimedOut)
        {
            throw new ToolException(
                $"The suite exited with code {report.ExitCode} without a report. See {repository.ToRelative(run.File("test-output.log"))}.");
        }

        if (await CodeState.ReadAsync(repository) != code)
        {
            throw new ToolException("The code changed during the run, so the results cannot be tied to it.");
        }

        var subject = new EvidenceSubject(
            code.Commit,
            code.WorkingTreeDirty,
            code.TreeSha256,
            demoFault is null ? "production" : $"demo-fault:{demoFault}");
        var execution = new EvidenceExecution(
            startedAt,
            finishedAt,
            sdkVersion,
            typeof(Verifier).Assembly.GetName().Version!.ToString(),
            files.Specification.Suite,
            File.Exists(assemblyPath) ? Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(assemblyPath))) : null);
        var evidence = EvidenceComposer.Compose(run.RunId, run.CreatedAtUtc, subject, execution, files, report);
        await run.SaveAsync(evidence, files.Specification);
        return new VerifiedRun(run, report, evidence);
    }

    private static async Task<string> DotnetAsync(Repository repository, params string[] arguments)
    {
        var result = await ChildProcess.RunAsync("dotnet", arguments, repository.Root, QueryTimeout);
        return result.ExitCode == 0
            ? Encoding.UTF8.GetString(result.Output).Trim()
            : throw new ToolException($"'dotnet {arguments[0]}' failed: {Encoding.UTF8.GetString(result.Output).Trim()}");
    }

    private static SourceFile? ReadIfExists(Repository repository, string fullPath) =>
        repository.ReadIfExists(repository.ToRelative(fullPath));
}
