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

    public static MatrixTheoryData<string, string> Cases =>
        new(["verify", "evaluate", "demo", "check"], ["GIT_DIR", "GIT_INDEX_FILE"]);

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task AnUnusableVariableChangesNothing(string command, string variable)
    {
        Assert.Equal(0, await FirstRunTests.Run(_scenario, "verify"));
        var evidence = _scenario.EvidencePath;
        var (exitCode, lines) = await RunAsync();

        await AttemptEnvironmentTests.With(new() { [variable] = await _scenario.UnusableAsync(variable) }, async () =>
        {
            var actual = await RunAsync();
            Assert.True(exitCode == actual.ExitCode, $"{actual.ExitCode}: {_scenario.Error}");
            Assert.Equal(lines, actual.Lines);
        });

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

    // The output would be the same, and the evidence would be about another repository.
    [Theory]
    [InlineData("GIT_DIR", ".git")]
    [InlineData("GIT_INDEX_FILE", ".git/index")]
    public async Task TheEvidenceIsAboutTheRepositoryOfTheFolder(string variable, string inTheOther)
    {
        using var other = new TemporaryRepository();
        await other.CommitAllAsync();

        await AttemptEnvironmentTests.With(new() { [variable] = Path.Combine(other.Root, inTheOther) }, async () =>
            Assert.Equal(0, await FirstRunTests.Run(_scenario, "verify")));

        Assert.Equal(_scenario.Approved, (string?)_scenario.Evidence["subject"]!["commit"]);
        Assert.False((bool)_scenario.Evidence["subject"]!["workingTreeDirty"]!);
    }
}
