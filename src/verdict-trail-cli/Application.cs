using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

internal static class ExitCodes
{
    public const int ReadyForReview = 0;
    public const int Blocked = 1;
    public const int InvalidInput = 2;
    public const int ToolError = 3;

    /// <summary>Only for <c>attempt</c> and <c>review-record</c>. In <c>guard</c> the same stop is <see cref="Blocked"/>.</summary>
    public const int NeedsPerson = 4;

    public static int For(Decision decision) =>
        decision.Status == DecisionStatus.ReadyForReview ? ReadyForReview : Blocked;

    public static int For(AttemptOutcome outcome) => outcome switch
    {
        AttemptOutcome.ReadyForReview => ReadyForReview,
        AttemptOutcome.Blocked => Blocked,
        AttemptOutcome.NeedsPerson => NeedsPerson,
        _ => ToolError,
    };
}

internal static class Application
{
    private const string Usage = """
        Usage (paths are relative to the repository root):
          verdict-trail evaluate --criteria <path> --links <path> --trx <path> [--observations <path>] [--exit-code <n>] [--summary-file <any path>]
          verdict-trail verify --criteria <path> --links <path> [--approval <any path>] [--summary-file <any path>]
          verdict-trail check --evidence <path>
          verdict-trail attempt --criteria <path> --links <path> --approval <any path> --bundle <any path> --revision <full SHA> --attempts <any folder>
          verdict-trail stop-hook --criteria <path> --links <path> --approval <any path> --bundle <any path> --attempts <any folder>
          verdict-trail review-packet --approval <any path> --attempts <any folder> --attempt <attempt id>
          verdict-trail review-record --approval <any path> --attempts <any folder> --attempt <attempt id> --reviewer <name> --answer <any path>
          verdict-trail guard --approval <any path> --bundle <any path> --revision <full SHA>
          verdict-trail replay --recording <path>
          verdict-trail demo
        """;

    public static async Task<int> RunAsync(
        string[] args,
        string workingDirectory,
        TextWriter output,
        TextWriter error,
        AttemptTools? tools = null,
        TextReader? input = null)
    {
        if (args.FirstOrDefault() == "stop-hook")
        {
            // Apart from the others, because its exit codes mean something else to the program that runs it.
            return await StopHookCommand.RunAsync(
                args[1..], workingDirectory, input ?? Console.In, output, tools ?? AttemptTools.Installed);
        }

        try
        {
            var repository = Repository.Find(workingDirectory);
            switch (args.FirstOrDefault())
            {
                case "evaluate":
                    return await EvaluateCommand.RunAsync(args[1..], repository, output);
                case "verify":
                    return await VerifyCommand.RunAsync(args[1..], repository, output, tools ?? AttemptTools.Installed);
                case "check":
                    return await CheckCommand.RunAsync(args[1..], repository, output);
                case "guard":
                    return await GuardCommand.RunAsync(args[1..], repository, output);
                case "attempt":
                    return await AttemptCommand.RunAsync(args[1..], repository, output, tools ?? AttemptTools.Installed);
                case "review-packet":
                    return await ReviewPacketCommand.RunAsync(args[1..], repository, output, tools ?? AttemptTools.Installed);
                case "review-record":
                    return await ReviewRecordCommand.RunAsync(args[1..], repository, output, tools ?? AttemptTools.Installed);
                case "replay":
                    return await ReplayCommand.RunAsync(args[1..], repository, output);
                case "demo":
                    return await DemoCommand.RunAsync(args[1..], repository, output, tools ?? AttemptTools.Installed);
                default:
                    throw new InvalidInputException(Usage);
            }
        }
        catch (InvalidInputException exception)
        {
            await error.WriteLineAsync(exception.Message);
            return ExitCodes.InvalidInput;
        }
        catch (ToolException exception)
        {
            await error.WriteLineAsync(exception.Message);
            return ExitCodes.ToolError;
        }
    }
}
