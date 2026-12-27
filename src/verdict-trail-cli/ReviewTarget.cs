using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>An attempt that is ready for review, checked again, and what its reviewer has to read.</summary>
/// <param name="Folder">Full path, with links resolved.</param>
/// <param name="Limit">With the records that were there before anything was saved.</param>
internal sealed record ReviewedAttempt(AttemptRecord Record, string Folder, byte[] Packet, CorrectionLimit Limit)
{
    public const string ReviewName = "review.json";

    public string PacketPath => Path.Combine(Folder, ReviewRecord.PacketName);

    /// <summary>Whether something is in the place of the review, right or not.</summary>
    public bool HasReviewFile => Path.Exists(ReviewPath);

    public string ReviewPath => Path.Combine(Folder, ReviewName);
}

/// <summary>
/// The attempt that a person named, once the judge and the verifier are known to be the approved ones. The attempt
/// itself is not trusted yet: the candidate's code ran beside it. See specs/agent-workflow/reviews.md.
/// </summary>
internal sealed class ReviewTarget
{
    private readonly Repository _judge;
    private readonly GitRunner _git;
    private readonly AttemptTools _tools;
    private readonly Approval _approval;
    private readonly SourceFile _rules;
    private readonly string _attempts;
    private readonly string _id;

    private ReviewTarget(
        Repository judge, GitRunner git, AttemptTools tools, Approval approval, SourceFile rules, string attempts, string id)
    {
        _judge = judge;
        _git = git;
        _tools = tools;
        _approval = approval;
        _rules = rules;
        _attempts = attempts;
        _id = id;
        Folder = RealPath.Of(Path.Combine(attempts, id));
    }

    /// <summary>Full path, with links resolved. It may not exist.</summary>
    public string Folder { get; }

    /// <exception cref="InvalidInputException">An option, a file or a place is not valid.</exception>
    /// <exception cref="ToolException">The judge or this verifier is not the approved one.</exception>
    public static async Task<ReviewTarget> ReadAsync(Options options, Repository judge, GitRunner git, AttemptTools tools)
    {
        var id = options.Required("--attempt");
        if (!AttemptRecord.IsAttemptId(id))
        {
            throw new InvalidInputException("--attempt: it must be the id of an attempt, which is the name of its folder.");
        }

        var approval = await Approval.ReadAsync(options, judge, git);
        var attempts = AttemptsFolder.Find(judge, options);
        AttemptSetup.RequireApprovedVerifier(approval.Scope, tools);
        return new ReviewTarget(judge, git, tools, approval, judge.Read("REVIEW.md"), attempts, id);
    }

    /// <exception cref="InvalidInputException">There is no attempt of this approval that is ready with that id.</exception>
    /// <exception cref="ToolException">Something in the folder does not support what the record says.</exception>
    public async Task<ReviewedAttempt> CheckAsync()
    {
        var records = await AttemptsFolder.ReadRecordsAsync(_attempts, _approval.Sha256, reviewTarget: _id);
        var record = records.SingleOrDefault(record => record.AttemptId == _id)
            ?? throw new InvalidInputException("--attempt: there is no attempt with that id and a record.");
        if (record.SchemaVersion != 1 || record.ApprovalSha256 != _approval.Sha256)
        {
            throw new InvalidInputException("--attempt: it belongs to another approval.");
        }

        if (record.Outcome != AttemptOutcome.ReadyForReview)
        {
            throw new InvalidInputException("--attempt: it is not ready for review.");
        }

        try
        {
            return new ReviewedAttempt(
                record, Folder, await WritePacketAsync(record), new CorrectionLimit(records, _approval.Sha256));
        }
        catch (Exception exception) when (exception is InvalidInputException or IOException or UnauthorizedAccessException)
        {
            // From here on, nothing that is wrong is a mistake in the options.
            throw new ToolException("A file of the attempt is missing, cannot be read or is not valid.", exception);
        }
    }

    private async Task<byte[]> WritePacketAsync(AttemptRecord record)
    {
        var scope = _approval.Scope;
        Require(
            record.ApprovedRevision == scope.ApprovedRevision && record.AllowedPaths.SequenceEqual(scope.AllowedPaths),
            "The record of the attempt does not say what the approval says.");
        var criteria = _judge.Read(record.CriteriaPath);
        var links = _judge.Read(record.LinksPath);
        Require(
            criteria.Sha256 == record.CriteriaSha256 && links.Sha256 == record.LinksSha256,
            "The criteria or the links are not those of the attempt.");

        using var bundle = await HandedInBundle.CopyAsync(Path.Combine(Folder, Attempt.BundleName), _tools.CopyTimeout);
        Require(await Attempt.HashAsync(bundle.File) == record.BundleSha256, "The bundle is not the one of the attempt.");
        using var candidate = await CandidateRepository.OpenAsync(
            _git, bundle.File, scope.ApprovedRevision, record.CandidateRevision);
        Require(
            scope.FindProblems(await candidate.CompareAsync()).Count == 0,
            "The candidate changes something outside the approved scope.");

        var evidence = await RecheckAsync(record);
        return ReviewPacket.Write(
            record,
            [.. new[] { _rules, criteria, links }.Select(file => new PacketFile(file.RelativePath, file.Content))],
            await candidate.ReadChangesAsync(),
            evidence.Content);
    }

    /// <summary>What the last step of the attempt checked, and what the record says about the evidence.</summary>
    private async Task<SourceFile> RecheckAsync(AttemptRecord record)
    {
        var checkout = new Repository(Path.Combine(Folder, Attempt.CheckoutName));
        await _git.RequireCheckoutAtAsync(checkout.Root, record.CandidateRevision);
        await _git.RequireJudgeAtAsync(_judge, record.ApprovedRevision);

        var file = checkout.Read(record.Evidence!.Path[$"{Attempt.CheckoutName}/".Length..]);
        Require(file.Sha256 == record.Evidence.Sha256, "The evidence is not the one of the attempt.");
        var evidence = Evidence.ParseWithoutApproval(file.Text);
        await Attempt.RequireCurrentAsync(checkout, evidence, Attempt.CommandEnvironment());
        Require(
            evidence is
            {
                Decision: { Status: DecisionStatus.ReadyForReview, Reasons.Count: 0 },
                Source: EvidenceSource.Generated,
                Subject: { WorkingTreeDirty: false, Variant: EvidenceSubject.RealCode },
            }
                && evidence.Subject.Commit == record.CandidateRevision
                && (evidence.Inputs.CriteriaPath, evidence.Inputs.CriteriaSha256) == (record.CriteriaPath, record.CriteriaSha256)
                && (evidence.Inputs.LinksPath, evidence.Inputs.LinksSha256) == (record.LinksPath, record.LinksSha256),
            "The evidence does not say that this candidate is ready.");
        return file;
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new ToolException(problem);
        }
    }
}
