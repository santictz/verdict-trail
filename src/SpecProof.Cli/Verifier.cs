using SpecProof.Core;

namespace SpecProof.Cli;

internal sealed record VerifiedRun(RunDirectory Directory, EvidenceSubject Subject, TestReport Report, Evidence Evidence);

/// <summary>Runs the linked suite and turns what it left behind into evidence about the current code.</summary>
internal static class Verifier
{
    private static readonly TimeSpan SuiteTimeout = TimeSpan.FromMinutes(5);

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
        var run = RunDirectory.Create(repository);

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
                ["SPECPROOF_OBSERVATIONS_DIR"] = run.FullPath,
                ["SPECPROOF_DEMO_FAULT"] = demoFault,

                // Build servers would outlive the run and keep its output streams open.
                ["MSBUILDDISABLENODEREUSE"] = "1",
                ["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0",
                ["UseSharedCompilation"] = "false",
            });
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
            WorkingTreeDirty: code.DiffSha256 is not null,
            code.DiffSha256,
            demoFault is null ? "production" : $"demo-fault:{demoFault}");
        var evidence = EvidenceComposer.Compose(run.RunId, run.CreatedAtUtc, subject, files, report);
        await File.WriteAllTextAsync(run.File("evidence.json"), evidence.ToJson());
        return new VerifiedRun(run, subject, report, evidence);
    }

    private static SourceFile? ReadIfExists(Repository repository, string fullPath) =>
        File.Exists(fullPath) ? repository.Read(repository.ToRelative(fullPath)) : null;
}
