using System.Reflection;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>The programs and limits of an attempt. Tests stand in for them.</summary>
/// <param name="Revision">The commit that this verifier was built from, or null when the build did not record it.</param>
internal sealed record AttemptTools(
    string? Revision, string Git, string Dotnet, string Bash, TimeSpan CommandTimeout, TimeSpan SharedChecksTimeout)
{
    public static AttemptTools Installed { get; } = new(
        RevisionIn(typeof(AttemptTools).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion),
        "git", "dotnet", "bash", TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15));

    /// <summary>The SDK writes the version as "0.2.0+(commit)".</summary>
    public static string? RevisionIn(string? version) =>
        null;
}

/// <summary>
/// Compares a candidate as <c>guard</c> does, verifies that same commit in its own checkout with this verifier, and
/// leaves a record. Runs from the judge checkout. See specs/agent-workflow/attempts.md.
/// </summary>
internal static class AttemptCommand
{
    public static Task<int> RunAsync(string[] args, Repository judge, TextWriter output, AttemptTools tools) =>
        throw new ToolException("Not implemented.");
}
