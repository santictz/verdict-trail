namespace VerdictTrail.Cli.Tests;

/// <summary>
/// Frozen checks 11 of specs/agent-workflow/frozen-checks.md. With a temporary folder of its own, because other tests
/// and other runs of the suite use the same names in the shared one.
/// </summary>
[Collection(nameof(ChangesTheEnvironment))]
public sealed class GuardTemporaryFolderTests : IAsyncLifetime
{
    private GuardScenario _scenario = null!;

    public async ValueTask InitializeAsync() => _scenario = await GuardScenario.CreateAsync();

    public ValueTask DisposeAsync()
    {
        _scenario?.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task NothingIsLeftBehindAndTheAgentsRepositoryIsNotNeeded()
    {
        await _scenario.Export();
        Directory.Move(_scenario.Agent, _scenario.PathOf("gone"));
        // A newer time makes Git want to refresh its index, which would be a write.
        File.SetLastWriteTimeUtc(Path.Combine(_scenario.Judge, "global.json"), DateTime.UtcNow.AddMinutes(-5));
        var before = Snapshot();
        var temporary = Directory.CreateDirectory(_scenario.PathOf("temporary")).FullName;

        // Unix reads the first name and Windows the second.
        await AttemptEnvironmentTests.With(new() { ["TMPDIR"] = temporary, ["TMP"] = temporary }, async () =>
        {
            Assert.Equal(0, await _scenario.Guard(_scenario.Approved));
            Assert.Equal(3, await _scenario.Guard(new string('a', 40)));
        });

        Assert.Equal(before, Snapshot());
        Assert.Empty(Directory.GetFileSystemEntries(temporary));
    }

    private string[] Snapshot() =>
    [
        .. Directory.EnumerateFiles(_scenario.Judge, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(file => $"{file} {AttemptScenario.Hash(file)}"),
    ];
}
