using System.Security.Cryptography;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>What a person approved, once the judge checkout is known to match.</summary>
/// <param name="Sha256">Hash of the file, which names this approval in the records.</param>
internal sealed record Approval(AgentScope Scope, string Sha256)
{
    private const string ProtectedPaths = "specs/agent-workflow/protected-paths.json";

    /// <exception cref="InvalidInputException">The option, a file or the place of the judge is not valid.</exception>
    /// <exception cref="ToolException">The judge has another revision, or changes of its own.</exception>
    public static async Task<Approval> ReadAsync(Options options, Repository judge, GitRunner git)
    {
        var folder = new DirectoryInfo(Path.Combine(judge.Root, ".git"));
        if (!folder.Exists || folder.LinkTarget is not null)
        {
            throw new InvalidInputException("The judge must be a clone with its own .git folder, not a link or a worktree.");
        }

        var (approval, sha256) = await ReadFileAsync(RealPath.OfFileOutside(judge, options, "--approval"));

        // Before anything is read from the judge, because its list of protected paths counts too.
        await git.RequireJudgeAtAsync(judge, AgentScope.ReadApprovedRevision(approval));
        var scope = AgentScope.Parse(
            approval,
            judge.ReadIfExists(ProtectedPaths)?.Text
                ?? throw new InvalidInputException($"The list of protected paths, '{ProtectedPaths}', does not exist."));
        return new Approval(scope, sha256);
    }

    private static async Task<(string Text, string Sha256)> ReadFileAsync(string path)
    {
        try
        {
            var content = await File.ReadAllBytesAsync(path);
            using var reader = new StreamReader(new MemoryStream(content));
            return (await reader.ReadToEndAsync(), Convert.ToHexStringLower(SHA256.HashData(content)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InvalidInputException("--approval: the file cannot be read.", exception);
        }
    }
}

/// <summary>What a person approved and the candidate to examine, once the judge checkout is known to match.</summary>
/// <param name="Bundle">Full path, with links resolved.</param>
internal sealed record ApprovedWork(AgentScope Scope, string ApprovalSha256, string Bundle, string Candidate)
{
    /// <exception cref="InvalidInputException">An option, a file or the place of the judge is not valid.</exception>
    /// <exception cref="ToolException">The judge has another revision, or changes of its own.</exception>
    public static async Task<ApprovedWork> ReadAsync(Options options, Repository judge, GitRunner git)
    {
        var candidate = options.Required("--revision");
        if (!AgentScope.IsRevision(candidate))
        {
            throw new InvalidInputException("--revision must be a full commit SHA in lowercase.");
        }

        var bundle = RealPath.OfFileOutside(judge, options, "--bundle");
        var approval = await Approval.ReadAsync(options, judge, git);
        return new ApprovedWork(approval.Scope, approval.Sha256, bundle, candidate);
    }
}
