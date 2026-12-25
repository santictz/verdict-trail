using VerdictTrail.Core;

namespace VerdictTrail.Cli.Tests;

/// <summary>The list that this repository really uses, not the one of the test scenarios.</summary>
public sealed class ProtectedPathsTests
{
    // Skills and agent 1. GuardCommandTests show that guard answers this error with exit code 2.
    [Theory]
    [InlineData(".claude/", ".claude/")]
    [InlineData(".claude/agents/", ".claude/")]
    [InlineData("specs/agent-workflow/", "specs/")]
    public void NoApprovalCanOpenWhatJudgesOrGuidesTheAgent(string allowed, string isProtected)
    {
        var error = Assert.Throws<InvalidInputException>(() => Scope(allowed));

        Assert.Contains($"would open the protected path '{isProtected}'", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheApiCanBeOpened() => Assert.Equal(Revision, Scope("samples/Reservations.Api/").ApprovedRevision);

    private static readonly string Revision = new('a', 40);

    private static AgentScope Scope(string allowed) => AgentScope.Parse(
        $$"""{"schemaVersion":1,"approvedRevision":"{{Revision}}","allowedPaths":["{{allowed}}"]}""",
        File.ReadAllText(Path.Combine(FindRoot(), "specs/agent-workflow/protected-paths.json")));

    private static string FindRoot()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "global.json"))) folder = Path.GetDirectoryName(folder)!;
        return folder;
    }
}
