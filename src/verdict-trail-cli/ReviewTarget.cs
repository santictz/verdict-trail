using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

internal sealed record ReviewedAttempt(AttemptRecord Record, string Folder, byte[] Packet, CorrectionLimit Limit);

internal sealed class ReviewTarget
{
    public static Task<ReviewTarget> ReadAsync(Options options, Repository judge, GitRunner git, AttemptTools tools) =>
        throw new NotImplementedException();

    public Task<ReviewedAttempt> CheckAsync() => throw new NotImplementedException();
}
