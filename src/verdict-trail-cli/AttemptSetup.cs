using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>What an attempt needs besides the candidate, once it is known to be out of the agent's reach.</summary>
/// <param name="Folder">Where the attempts are, with links resolved.</param>
internal sealed record AttemptSetup(SpecificationFiles Files, string Folder)
{
    /// <exception cref="InvalidInputException">An option, a file or a place is not valid.</exception>
    /// <exception cref="ToolException">This verifier is not the approved one.</exception>
    public static AttemptSetup Read(Repository judge, AgentScope scope, Options options, AttemptTools tools)
    {
        var setup = new AttemptSetup(ReadSpecification(judge, scope, options), AttemptsFolder.Find(judge, options));
        RequireApprovedVerifier(scope, tools);
        return setup;
    }

    /// <exception cref="ToolException">This verifier is not the approved one.</exception>
    public static void RequireApprovedVerifier(AgentScope scope, AttemptTools tools)
    {
        if (tools.Revision != scope.ApprovedRevision)
        {
            throw new ToolException("This verifier was not built from the approved revision. Build the judge checkout again.");
        }
    }

    // What decides the verdict has to exist before anything is created, where the agent may not change it.
    private static SpecificationFiles ReadSpecification(Repository judge, AgentScope scope, Options options)
    {
        var criteria = options.RequiredIn(judge, "--criteria");
        var links = options.RequiredIn(judge, "--links");
        var files = SpecificationFiles.Read(judge, criteria, links);
        var suite = files.Specification.Suite;
        if (!File.Exists(judge.Resolve(suite)))
        {
            throw new InvalidInputException($"Suite '{suite}' does not exist.");
        }

        foreach (var path in new[] { criteria, links, suite })
        {
            if (scope.Opens(judge.ToRelative(Path.Combine(judge.Root, path))) || scope.Opens(judge.ToRelative(judge.Resolve(path))))
            {
                throw new InvalidInputException($"'{path}' is in a folder that the agent may change.");
            }
        }

        return files;
    }
}
