using static VerdictTrail.Cli.Tests.ApprovedChecksScenario;

namespace VerdictTrail.Cli.Tests;

/// <summary>Approved checks 11, 12, 14 and 17. Alone, because the variables belong to the whole process.</summary>
[Collection(nameof(ChangesTheEnvironment))]
public sealed class ApprovedChecksEnvironmentTests : IAsyncLifetime
{
    private ApprovedChecksScenario _scenario = null!;

    public async ValueTask InitializeAsync() => _scenario = await CreateAsync();

    public ValueTask DisposeAsync()
    {
        _scenario?.Dispose();
        return ValueTask.CompletedTask;
    }

    // Approved checks 11
    [Theory]
    [InlineData("GIT_DIR")]
    [InlineData("GIT_INDEX_FILE")]
    [InlineData("GIT_WORK_TREE")]
    public async Task TheVariablesOfGitPointNowhereElse(string name)
    {
        _scenario.Write(Suite + "RuleTests.cs", "edited");

        await AttemptEnvironmentTests.With(new() { [name] = await _scenario.UnusableAsync(name) }, async () =>
            Assert.Equal(1, await _scenario.Verify()));

        Assert.Equal([$"checks-changed:{Suite}RuleTests.cs"], _scenario.Reasons);
    }

    // Approved checks 12
    [Theory]
    [InlineData("Directory.Build.targets", "")]
    [InlineData("Directory.Build.props", "deeper")]
    [InlineData(".git", "")]
    public async Task ATemporaryFolderThatWouldChangeTheBuildIsRefused(string file, string below)
    {
        var temporary = Directory.CreateDirectory(_scenario.PathOf("temporary")).FullName;
        await File.WriteAllTextAsync(Path.Combine(temporary, file), "", TestContext.Current.CancellationToken);
        var folder = Directory.CreateDirectory(Path.Combine(temporary, below)).FullName;

        await AttemptEnvironmentTests.With(new() { ["TMPDIR"] = folder }, async () => Assert.Equal(2, await _scenario.Verify()));

        Assert.Contains(file == ".git" ? "Git repository" : file, _scenario.Error);
        Assert.Empty(_scenario.Runs);
    }

    // Approved checks 17
    [Theory]
    [InlineData("rule", "", 0)]
    [InlineData("defect", "", 1)]
    [InlineData("rule", "exit 1", 3)]
    public async Task BothCopiesAreGoneAndTheRepositoryKeepsItsFiles(string rule, string duringTheSuite, int exitCode)
    {
        _scenario.Write(Rule, rule);
        _scenario.During("test", duringTheSuite);
        var before = Snapshot();
        var temporary = Directory.CreateDirectory(_scenario.PathOf("temporary")).FullName;

        await AttemptEnvironmentTests.With(new() { ["TMPDIR"] = temporary }, async () =>
            Assert.Equal(exitCode, await _scenario.Verify()));

        Assert.Empty(Directory.GetFileSystemEntries(temporary));
        Assert.Equal(before, Snapshot());
    }

    // Approved checks 14
    [Fact]
    public async Task WithoutAnApprovalOnlyTheOutputAndTheReportSaySo()
    {
        const string line = "Approved checks: not compared";
        await AttemptEnvironmentTests.With(new() { ["PATH"] = $"{_scenario.PathOf("")}:{Environment.GetEnvironmentVariable("PATH")}" }, async () =>
            Assert.Equal(0, await _scenario.RunAsync("verify", "--criteria", Criteria, "--links", Links)));

        Assert.Contains($"  {line}\n", _scenario.Output);
        Assert.Contains($"\n- {line}\n", await File.ReadAllTextAsync(
            Path.Combine(_scenario.Run, "report.md"), TestContext.Current.CancellationToken));
        Assert.Equal(2, (int)_scenario.Evidence["schemaVersion"]!);
        Assert.False(_scenario.Evidence.AsObject().ContainsKey("approved"));
        Assert.Equal(0, await _scenario.Check());
        Assert.DoesNotContain(line, _scenario.Output);

        Assert.Equal(1, await _scenario.RunAsync("evaluate", "--criteria", Criteria, "--links", Links, "--trx",
            Path.GetRelativePath(_scenario.Root, Path.Combine(_scenario.Run, "results.trx")), "--exit-code", "0"));
        Assert.DoesNotContain(line, _scenario.Output);
        Assert.All(
            _scenario.Runs.Select(run => File.ReadAllText(Path.Combine(run, "report.md"))).Where(text => text.Contains("imported")),
            text => Assert.DoesNotContain(line, text));
    }

    private string[] Snapshot() =>
    [
        .. Directory.EnumerateFiles(_scenario.Root, "*", SearchOption.AllDirectories)
            .Where(file => !file.StartsWith(_scenario.InRepository("artifacts/"), StringComparison.Ordinal))
            .Order(StringComparer.Ordinal).Select(file => $"{file} {AttemptScenario.Hash(file)}"),
    ];

    // Test frameworks 7 of specs/verify/test-frameworks.md
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AVariableDoesNotChooseThePlatformOfTheSuite(bool withApproval)
    {
        _scenario.During("test", "echo \"[$DOTNET_TEST_RUNNER]\" >> \"$here/runner\"");

        await AttemptEnvironmentTests.With(new() { ["DOTNET_TEST_RUNNER"] = "Microsoft.Testing.Platform" }, async () =>
            Assert.Equal(0, withApproval
                ? await _scenario.Verify()
                : await _scenario.RunAsync("verify", "--criteria", Criteria, "--links", Links)));

        var runners = await File.ReadAllLinesAsync(_scenario.PathOf("runner"), TestContext.Current.CancellationToken);
        Assert.Equal(withApproval ? ["[]", "[]"] : ["[]"], runners);
    }
}
