using System.Security.Cryptography;
using System.Text;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>
/// Saves what a reviewer answered about a packet, and its verdict. It approves nothing. See specs/agent-workflow/reviews.md.
/// </summary>
internal static class ReviewRecordCommand
{
    private const string AnswerOption = "--answer";
    private const string AnswerName = "review.md";
    private const string RecordName = "review.json";
    private const int MaxBytes = 1024 * 1024;

    /// <param name="readAnswer">Reads the file of the answer. Tests stand in for it.</param>
    public static async Task<int> RunAsync(
        string[] args, Repository judge, TextWriter output, AttemptTools tools, Func<string, Task<byte[]>>? readAnswer = null)
    {
        readAnswer ??= path => RegularFile.ReadAsync(path, AnswerOption, MaxBytes, tools.CopyTimeout);
        var options = new Options(args, "--approval", "--attempts", "--attempt", "--reviewer", AnswerOption);
        var reviewer = options.Required("--reviewer");
        if (!ReviewRecord.IsReviewer(reviewer))
        {
            throw new InvalidInputException("--reviewer: it must be a name of up to 100 characters, on one line and without hidden ones.");
        }

        var answerPath = RealPath.OfPathOutside(judge, options, AnswerOption);
        var target = await ReviewTarget.ReadAsync(options, judge, new GitRunner(tools.Git), tools);
        if (RealPath.IsInside(target.Folder, answerPath))
        {
            throw new InvalidInputException($"{AnswerOption}: the file must be outside the folder of the attempt.");
        }

        var attempt = await target.CheckAsync();
        await RequireNoReviewAsync(attempt, tools);
        await RequirePacketAsync(attempt, tools);
        var answer = await readAnswer(answerPath);
        var review = await SaveAsync(attempt, reviewer, answer);

        var left = attempt.Limit.AttemptsLeft;
        var isPass = review.Verdict == ReviewVerdict.Pass;
        await output.WriteLineAsync($"  Attempt:   {review.AttemptId}");
        await output.WriteLineAsync($"  Candidate: {review.CandidateRevision}");
        await output.WriteLineAsync($"  Reviewer:  {review.Reviewer}");
        await output.WriteLineAsync($"  Verdict:   {(isPass ? "PASS. It is not an approval: a person decides."
            : left == 0 ? "FAIL. No corrections are left, so a person continues."
            : "FAIL. The agent may correct it.")}");
        await output.WriteLineAsync($"  Corrections left: {left}");
        await output.WriteLineAsync($"  Answer:    {Path.Combine(attempt.Folder, AnswerName)}");
        await output.WriteLineAsync($"  Saved to:  {Path.Combine(attempt.Folder, RecordName)}");
        return isPass ? ExitCodes.ReadyForReview : left == 0 ? ExitCodes.NeedsPerson : ExitCodes.Blocked;
    }

    /// <param name="answer">What is parsed, saved and hashed. Its file is not read again.</param>
    /// <exception cref="InvalidInputException">The answer has no verdict about this commit.</exception>
    private static async Task<ReviewRecord> SaveAsync(ReviewedAttempt attempt, string reviewer, byte[] answer)
    {
        var review = Describe(attempt, reviewer, DateTimeOffset.UtcNow, answer);
        try
        {
            // The record is the last one, because an answer without it is not a review yet.
            await RegularFile.ReplaceAsync(Path.Combine(attempt.Folder, AnswerName), answer);
            await RegularFile.ReplaceAsync(Path.Combine(attempt.Folder, RecordName), Encoding.UTF8.GetBytes(review.ToJson()));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ToolException("The review could not be saved.", exception);
        }

        return review;
    }

    private static async Task RequireNoReviewAsync(ReviewedAttempt attempt, AttemptTools tools)
    {
        if (!Path.Exists(Path.Combine(attempt.Folder, RecordName)))
        {
            return;
        }

        throw await HasValidReviewAsync(attempt, tools)
            ? new InvalidInputException("The attempt already has a review. To have the commit reviewed again, run another attempt.")
            : new ToolException($"'{RecordName}' is already there and does not match the attempt, its packet and its answer.");
    }

    private static async Task<bool> HasValidReviewAsync(ReviewedAttempt attempt, AttemptTools tools)
    {
        try
        {
            var review = ReviewRecord.Parse(await ReadAsync(RecordName, MaxBytes));
            var answer = await ReadAsync(AnswerName, MaxBytes);
            var packet = await ReadAsync(ReviewedAttempt.PacketName, attempt.Packet.Length);
            return packet.AsSpan().SequenceEqual(attempt.Packet)
                && review == Describe(attempt, review.Reviewer, review.RecordedAtUtc, answer);
        }
        catch (InvalidInputException)
        {
            return false;
        }

        Task<byte[]> ReadAsync(string name, long maxBytes) =>
            RegularFile.ReadAsync(Path.Combine(attempt.Folder, name), name, maxBytes, tools.CopyTimeout);
    }

    private static async Task RequirePacketAsync(ReviewedAttempt attempt, AttemptTools tools)
    {
        if (!Path.Exists(attempt.PacketPath))
        {
            throw new InvalidInputException("The attempt has no packet. Write it with review-packet and give it to the reviewer.");
        }

        byte[] saved;
        try
        {
            saved = await RegularFile.ReadAsync(attempt.PacketPath, "The packet", attempt.Packet.Length, tools.CopyTimeout);
        }
        catch (InvalidInputException exception)
        {
            throw new ToolException("The packet changed after it was written, or cannot be read.", exception);
        }

        if (!saved.AsSpan().SequenceEqual(attempt.Packet))
        {
            throw new ToolException("The packet changed after it was written.");
        }
    }

    /// <exception cref="InvalidInputException">The answer has no verdict about this commit.</exception>
    private static ReviewRecord Describe(
        ReviewedAttempt attempt, string reviewer, DateTimeOffset recordedAt, byte[] answer) => new(
            attempt.Record.AttemptId,
            attempt.Record.CandidateRevision,
            attempt.Record.ApprovalSha256,
            reviewer,
            ReviewAnswer.ReadVerdict(answer, attempt.Record.CandidateRevision),
            recordedAt,
            Hash(attempt.Packet),
            Hash(answer));

    private static string Hash(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));
}
