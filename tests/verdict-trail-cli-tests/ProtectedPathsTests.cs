using VerdictTrail.Core;

namespace VerdictTrail.Cli.Tests;

/// <summary>The list that this repository really uses, not the one of the test scenarios.</summary>
public sealed class ProtectedPathsTests
{
    // Skills and agent 1
    [Theory]
    [InlineData(".claude/")]
    [InlineData(".claude/agents/")]
    [InlineData("specs/agent-workflow/")]
    public void NoApprovalCanOpenWhatJudgesOrGuidesTheAgent(string path)
    {
        var approval = $$"""{"schemaVersion":1,"approvedRevision":"{{new string('a', 40)}}","allowedPaths":["{{path}}"]}""";
        var list = File.ReadAllText(Path.Combine(FindRoot(), "specs/agent-workflow/protected-paths.json"));

        Assert.Throws<InvalidInputException>(() => AgentScope.Parse(approval, list));
    }

    private static string FindRoot()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "global.json"))) folder = Path.GetDirectoryName(folder)!;
        return folder;
    }
}
