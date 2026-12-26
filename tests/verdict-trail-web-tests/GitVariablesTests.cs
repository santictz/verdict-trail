using VerdictTrail.Web.Runs;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Tests;

/// <summary>NuGet tool 19. Alone, because the variables belong to the whole process.</summary>
[Collection(nameof(ChangesTheEnvironment))]
public sealed class GitVariablesTests : EvidenceFolder
{
    [Theory]
    [InlineData("GIT_DIR")]
    [InlineData("GIT_INDEX_FILE")]
    public async Task TheyDoNotTakeTheDashboardToAnotherRepository(string name)
    {
        CommitNothing();
        Write(Folder + "/evidence.json", Make(
            Copy("specs/reservations/criteria.json"), Copy("specs/reservations/links.json"),
            Write(Report, await File.ReadAllTextAsync(
                Path.Combine(AppContext.BaseDirectory, "fixtures/trx/correct.trx"), TestContext.Current.CancellationToken))).ToJson());
        var index = Path.Combine(root, Folder, "not-an-index");
        await File.WriteAllTextAsync(index, "not an index", TestContext.Current.CancellationToken);
        var before = Environment.GetEnvironmentVariable(name);
        Environment.SetEnvironmentVariable(name, name == "GIT_DIR" ? "/from-the-user" : index);
        try
        {
            var run = Assert.Single((await new RunReader(new Repository(root)).LoadAsync()).Runs);

            Assert.Empty(run.Summary.Current.Reasons);
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, before);
        }
    }
}

[CollectionDefinition(nameof(ChangesTheEnvironment), DisableParallelization = true)]
public sealed class ChangesTheEnvironment;
