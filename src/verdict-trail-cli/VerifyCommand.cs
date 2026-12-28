using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

internal static class VerifyCommand
{
    private const string NotCompared = "Approved checks: not compared";

    public static async Task<int> RunAsync(string[] args, Repository repository, TextWriter output, AttemptTools tools)
    {
        var options = new Options(args, "--criteria", "--links", "--approval", "--summary-file");
        // Before anything runs, and not when the report is ready.
        var summary = options.Optional("--summary-file");
        if (summary is not null) RealPath.OfOption(options, "--summary-file");
        var files = SpecificationFiles.Read(repository, options.RequiredIn(repository, "--criteria"), options.RequiredIn(repository, "--links"));

        var (directory, evidence, timedOut) = options.Optional("--approval") is null
            ? await RunAloneAsync(repository, files, tools.Dotnet)
            : await ApprovedVerifier.RunAsync(repository, files, options, tools);

        SummaryPrinter.Print(evidence, files.Specification, output);
        if (evidence.Approved is null)
        {
            await output.WriteLineAsync($"  {NotCompared}");
        }

        await output.WriteLineAsync($"  Saved to:  {repository.ToRelative(directory.File("evidence.json"))}");
        await directory.AppendReportAsync(summary);
        return timedOut ? ExitCodes.ToolError : ExitCodes.For(evidence.Decision);
    }

    private static async Task<(RunDirectory Directory, Core.Evidence Evidence, bool TimedOut)> RunAloneAsync(
        Repository repository, SpecificationFiles files, string dotnet)
    {
        var run = await Verifier.RunAsync(repository, files, dotnet);
        await File.AppendAllTextAsync(run.Directory.File("report.md"), $"- {NotCompared}\n");
        return (run.Directory, run.Evidence, run.Report.TimedOut);
    }
}
