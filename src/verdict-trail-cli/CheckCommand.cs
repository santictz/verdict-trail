using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>Tells whether saved evidence still describes the code and files on disk.</summary>
internal static class CheckCommand
{
    public static async Task<int> RunAsync(string[] args, Repository repository, TextWriter output)
    {
        var options = new Options(args, "--evidence");
        var evidence = Evidence.Parse(repository.Read(options.RequiredIn(repository, "--evidence")).Text);

        var decision = await EvidenceChecker.CheckAsync(repository, evidence);

        await output.WriteLineAsync($"  Run:       {evidence.RunId}");
        SummaryPrinter.PrintDecision(decision, output);
        return ExitCodes.For(decision);
    }
}
