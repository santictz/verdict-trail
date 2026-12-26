namespace VerdictTrail.Cli.Tests;

/// <summary>Attempts 12 of specs/agent-workflow/attempts.md. Alone, because the variables belong to the whole process.</summary>
[Collection(nameof(ChangesTheEnvironment))]
public sealed class AttemptEnvironmentTests : IAsyncLifetime
{
    private AttemptScenario _scenario = null!;

    public async ValueTask InitializeAsync() => _scenario = await AttemptScenario.CreateAsync();

    public ValueTask DisposeAsync()
    {
        _scenario?.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task TheVariablesOfTheUserReachNoCommand()
    {
        var candidate = await _scenario.AllowedCandidate();
        string[] commands = ["--version", "restore", "build", "msbuild", "test", "check"];
        foreach (var command in commands) _scenario.During(command, $"env >> \"$here/env-{command}\"");
        _scenario.Tools = _scenario.Tools with
        {
            Git = _scenario.Script("git-stand-in", $"""
                #!/bin/sh
                env >> '{_scenario.Work.PathOf("env-git")}'
                exec git "$@"
                """),
        };

        await With(
            new()
            {
                ["GIT_DIR"] = "/from-the-user",
                ["VERDICT_TRAIL_DEMO_FAULT"] = "/from-the-user",
                ["VERDICT_TRAIL_OTHER"] = "/from-the-user",
                ["GITHUB_STEP_SUMMARY"] = "/from-the-user",
            },
            async () => Assert.Equal(0, await _scenario.Run(candidate)));

        foreach (var command in commands.Append("git"))
        {
            Assert.DoesNotContain("/from-the-user", await ReadAsync($"env-{command}"));
        }

        foreach (var command in commands)
        {
            var variables = (await ReadAsync($"env-{command}")).Split('\n');
            Assert.Contains("GIT_CONFIG_NOSYSTEM=1", variables);
            Assert.Contains("GIT_CONFIG_GLOBAL=/dev/null", variables);
        }
    }

    [Fact]
    public async Task TheHooksAndMonitorsOfTheUserDoNotRun()
    {
        var ran = _scenario.Work.PathOf("ran");
        var home = Directory.CreateDirectory(_scenario.Work.PathOf("home")).FullName;
        _scenario.Script("home/post-checkout", $"#!/bin/sh\necho hook >> '{ran}'");
        _scenario.Script("home/monitor", $"#!/bin/sh\necho monitor >> '{ran}'");
        await File.WriteAllTextAsync(
            Path.Combine(home, ".gitconfig"),
            $"[core]\n\thooksPath = {home}\n\tfsmonitor = {home}/monitor\n",
            TestContext.Current.CancellationToken);
        _scenario.During("check", "git status --porcelain && git checkout --quiet --detach HEAD");
        var candidate = await _scenario.AllowedCandidate();

        // Without GIT_CONFIG_GLOBAL, which an attempt sets for this suite when it verifies this repository.
        await With(new() { ["HOME"] = home, ["XDG_CONFIG_HOME"] = home, ["GIT_CONFIG_GLOBAL"] = null }, async () =>
        {
            Assert.Equal(0, await _scenario.Run(candidate));
            Assert.False(File.Exists(ran));

            // The same settings do run the hook when nothing leaves them out.
            await _scenario.Work.Git(_scenario.Work.Agent, "checkout", "--quiet", "--detach", "HEAD");
            Assert.Contains("hook", await File.ReadAllTextAsync(ran, TestContext.Current.CancellationToken));
        });
    }

    private Task<string> ReadAsync(string name) =>
        File.ReadAllTextAsync(_scenario.Work.PathOf(name), TestContext.Current.CancellationToken);

    internal static async Task With(Dictionary<string, string?> variables, Func<Task> action)
    {
        // Git reads a missing index as an empty one, which hardly changes an answer: a test with it could not fail.
        if (variables.GetValueOrDefault("GIT_INDEX_FILE") is { } index) Assert.True(File.Exists(index), $"'{index}' does not exist.");
        var before = variables.Keys.ToDictionary(name => name, Environment.GetEnvironmentVariable);
        foreach (var (name, value) in variables) Environment.SetEnvironmentVariable(name, value);
        try
        {
            await action();
        }
        finally
        {
            foreach (var (name, value) in before) Environment.SetEnvironmentVariable(name, value);
        }
    }
}

[CollectionDefinition(nameof(ChangesTheEnvironment), DisableParallelization = true)]
public sealed class ChangesTheEnvironment;
