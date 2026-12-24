using VerdictTrail.Core;

namespace VerdictTrail.Cli;

internal static class ReviewRecordCommand
{
    public static Task<ReviewRecord> SaveAsync(ReviewedAttempt attempt, string reviewer, byte[] answer) =>
        throw new NotImplementedException();
}
