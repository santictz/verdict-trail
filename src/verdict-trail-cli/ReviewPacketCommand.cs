using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>Writes the only file that an independent reviewer needs. See specs/agent-workflow/reviews.md.</summary>
internal static class ReviewPacketCommand
{
    public static async Task<int> RunAsync(string[] args, Repository judge, TextWriter output, AttemptTools tools)
    {
        var options = new Options(args, "--approval", "--attempts", "--attempt");
        var target = await ReviewTarget.ReadAsync(options, judge, new GitRunner(tools.Git), tools);
        var attempt = await target.CheckAsync();
        if (Path.Exists(attempt.PacketPath))
        {
            throw new InvalidInputException($"The attempt already has a packet: {attempt.PacketPath}");
        }

        if (attempt.HasReviewFile)
        {
            throw new ToolException($"'{ReviewedAttempt.ReviewName}' is already there, but its packet is not. A new one would hide it.");
        }

        try
        {
            await RegularFile.ReplaceAsync(attempt.PacketPath, attempt.Packet);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ToolException("The packet could not be saved.", exception);
        }

        await output.WriteLineAsync($"  Attempt:   {attempt.Record.AttemptId}");
        await output.WriteLineAsync($"  Candidate: {attempt.Record.CandidateRevision}");
        await output.WriteLineAsync($"  Packet:    {attempt.PacketPath}, {attempt.Packet.Length} bytes");
        return ExitCodes.ReadyForReview;
    }
}
