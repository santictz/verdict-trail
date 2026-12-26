using static VerdictTrail.Cli.Tests.ApprovedChecksScenario;

namespace VerdictTrail.Cli.Tests;

/// <summary>NuGet tool 19. Alone, because the variables belong to the whole process.</summary>
[Collection(nameof(ChangesTheEnvironment))]
public sealed class FirstRunEnvironmentTests : IAsyncLifetime
{
    private ApprovedChecksScenario _scenario = null!;

    public async ValueTask InitializeAsync() => _scenario = await FirstRunTests.CreateWithTheDemoAsync();

    public ValueTask DisposeAsync()
    {
        _scenario?.Dispose();
        return ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData("verify")]
    [InlineData("evaluate")]
    [InlineData("demo")]
    [InlineData("check")]
    public async Task TheVariablesOfGitPointNowhereElse(string command)
    {
        // Another repository with other files, so that following a variable gives another answer and not only an error.
        using var other = new TemporaryRepository();
        await other.CommitAllAsync();
        Assert.Equal(0, await FirstRunTests.Run(_scenario, "verify"));
        var evidence = _scenario.EvidencePath;
        var (exitCode, lines) = await RunAsync();

        foreach (var variables in new Dictionary<string, string?>[]
        {
            new() { ["GIT_DIR"] = Path.Combine(other.Root, ".git") },
            new() { ["GIT_INDEX_FILE"] = Path.Combine(other.Root, ".git/index") },
            new() { ["GIT_DIR"] = "/from-the-user", ["GIT_INDEX_FILE"] = "/from-the-user" },
        })
        {
            await AttemptEnvironmentTests.With(variables, async () =>
            {
                var actual = await RunAsync();
                Assert.True(exitCode == actual.ExitCode, $"{actual.ExitCode}: {_scenario.Error}");
                Assert.Equal(lines, actual.Lines);
            });
        }

        async Task<(int ExitCode, string[] Lines)> RunAsync()
        {
            var result = command == "check"
                ? await _scenario.RunAsync("check", "--evidence", evidence)
                : await FirstRunTests.Run(_scenario, command);
            // The name of each run is different.
            return (result, [.. _scenario.Output.Split('\n').Where(line => !line.Contains("artifacts/runs/", StringComparison.Ordinal)
                && !line.Contains("Run:", StringComparison.Ordinal))]);
        }
    }

    // The evidence is about this repository, and not only the answer.
    [Fact]
    public async Task TheEvidenceNamesTheCommitOfTheFolder()
    {
        using var other = new TemporaryRepository();

        await AttemptEnvironmentTests.With(new() { ["GIT_DIR"] = Path.Combine(other.Root, ".git") }, async () =>
            Assert.Equal(0, await FirstRunTests.Run(_scenario, "verify")));

        Assert.Equal(_scenario.Approved, (string?)_scenario.Evidence["subject"]!["commit"]);
        Assert.False((bool)_scenario.Evidence["subject"]!["workingTreeDirty"]!);
    }
}
