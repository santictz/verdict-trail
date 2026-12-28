using System.Globalization;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>Evaluates a report produced elsewhere. Nothing ties it to the current code, so it never approves.</summary>
internal static class EvaluateCommand
{
    public static async Task<int> RunAsync(string[] args, Repository repository, TextWriter output)
    {
        var options = new Options(args, "--criteria", "--links", "--trx", "--observations", "--exit-code", "--summary-file");
        // Before anything runs, and not when the report is ready.
        var summary = options.Optional("--summary-file");
        if (summary is not null) RealPath.OfOption(options, "--summary-file");
        var files = SpecificationFiles.Read(repository, options.RequiredIn(repository, "--criteria"), options.RequiredIn(repository, "--links"));
        var report = new TestReport(
            repository.Read(options.RequiredIn(repository, "--trx")),
            options.OptionalIn(repository, "--observations") is { } path ? repository.Read(path) : null,
            options.Optional("--exit-code") is { } exitCode ? ParseExitCode(exitCode) : null);

        await RunsFolder.RequireReadyAsync(repository);
        var run = RunDirectory.Create(repository);
        var evidence = EvidenceComposer.Compose(run.RunId, run.CreatedAtUtc, subject: null, execution: null, files, report);
        await run.SaveAsync(evidence, files.Specification);

        SummaryPrinter.Print(evidence, files.Specification, output);
        await output.WriteLineAsync($"  Saved to:  {repository.ToRelative(run.File("evidence.json"))}");
        await run.AppendReportAsync(summary);
        return ExitCodes.For(evidence.Decision);
    }

    private static int ParseExitCode(string text) =>
        int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new InvalidInputException($"Exit code '{text}' is not a number.");
}
