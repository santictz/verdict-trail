using SpecProof.Core;

namespace SpecProof.Cli;

internal static class ExitCodes
{
    public const int ReadyForReview = 0;
    public const int Blocked = 1;
    public const int InvalidInput = 2;
    public const int ToolError = 3;

    public static int For(Decision decision) =>
        decision.Status == DecisionStatus.ReadyForReview ? ReadyForReview : Blocked;
}

/// <summary>The tool itself could not do its job, so there is no verdict about the code.</summary>
internal sealed class ToolException(string message, Exception? innerException = null)
    : Exception(message, innerException);

internal static class Application
{
    private const string Usage = """
        Usage (paths are relative to the repository root):
          specproof evaluate --criteria <path> --links <path> --trx <path> [--observations <path>] [--exit-code <n>] [--summary-file <any path>]
          specproof verify --criteria <path> --links <path> [--summary-file <any path>]
          specproof check --evidence <path>
          specproof demo
        """;

    public static async Task<int> RunAsync(
        string[] args, string workingDirectory, TextWriter output, TextWriter error)
    {
        try
        {
            var repository = Repository.Find(workingDirectory);
            switch (args.FirstOrDefault())
            {
                case "evaluate":
                    return await EvaluateCommand.RunAsync(args[1..], repository, output);
                case "verify":
                    return await VerifyCommand.RunAsync(args[1..], repository, output);
                case "check":
                    return await CheckCommand.RunAsync(args[1..], repository, output);
                case "demo":
                    return await DemoCommand.RunAsync(args[1..], repository, output);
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
