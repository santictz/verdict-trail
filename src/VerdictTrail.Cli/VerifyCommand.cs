using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

internal static class VerifyCommand
{
    public static async Task<int> RunAsync(string[] args, Repository repository, TextWriter output)
    {
        var options = new Options(args, "--criteria", "--links", "--summary-file");
        var files = SpecificationFiles.Read(repository, options.Required("--criteria"), options.Required("--links"));

        var run = await Verifier.RunAsync(repository, files);

        SummaryPrinter.Print(run.Evidence, files.Specification, output);
        await output.WriteLineAsync($"  Saved to:  {repository.ToRelative(run.Directory.File("evidence.json"))}");
        await run.Directory.AppendReportAsync(options.Optional("--summary-file"));
        return run.Report.TimedOut ? ExitCodes.ToolError : ExitCodes.For(run.Evidence.Decision);
    }
}
