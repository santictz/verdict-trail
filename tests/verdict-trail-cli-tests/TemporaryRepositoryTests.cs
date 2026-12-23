namespace VerdictTrail.Cli.Tests;

public class TemporaryRepositoryTests
{
    // "git commit" can start maintenance and return before it ends. Deleting the folder then fails now and then.
    // Here Git waits for it and always has something to write, so the test does not depend on timing.
    [Fact]
    public async Task ACommitStartsNoMaintenanceThatCouldOutliveIt()
    {
        using var repository = new TemporaryRepository();
        await repository.GitAsync("init", "--quiet");
        // The settings of the computer could turn it off and hide a missing option.
        await repository.GitAsync("config", "maintenance.auto", "true");
        await repository.GitAsync("config", "maintenance.autoDetach", "false");
        await repository.GitAsync("config", "maintenance.commit-graph.enabled", "true");
        await repository.GitAsync("config", "maintenance.commit-graph.auto", "-1");

        await repository.CommitAllAsync();

        Assert.False(Directory.Exists(Path.Combine(repository.Root, ".git/objects/info/commit-graphs")));
    }
}
