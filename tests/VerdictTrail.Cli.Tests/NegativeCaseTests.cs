namespace VerdictTrail.Cli.Tests;

/// <summary>Results that look fine at a glance and must not get through. Stale evidence is in <see cref="CheckCommandTests"/>.</summary>
public sealed class NegativeCaseTests : IDisposable
{
    private const string Imported = "evidence-not-bound-to-code";

    private readonly TemporaryRepository _repository = new();

    public void Dispose() => _repository.Dispose();

    [Fact]
    public Task SkippedLinkedTest() =>
        AssertBlockedAsync("skipped.trx", 0, "criterion-unverified:AC-01", Imported);

    [Fact]
    public Task RunWithoutTests() => AssertBlockedAsync(
        "empty.trx",
        8,
        "criterion-unverified:AC-01",
        "criterion-unverified:AC-02",
        "criterion-unverified:AC-03",
        "criterion-unverified:AC-04",
        "criterion-unverified:AC-05",
        "no-tests-discovered",
        "test-process-exit-code:8",
        Imported);

    [Fact]
    public Task PassingReportWithANonZeroExitCode() =>
        AssertBlockedAsync("correct.trx", 2, "test-process-exit-code:2", Imported);

    [Theory]
    [InlineData("specs/reservations/criteria.json")]
    [InlineData("specs/reservations/links.json")]
    [InlineData("fixtures/trx/correct.trx")]
    [InlineData("observations.jsonl")]
    public async Task MalformedFile(string path)
    {
        _repository.Write("observations.jsonl", "");
        _repository.Write(path, "{ not valid");

        Assert.Equal(2, (await EvaluateAsync("correct.trx", 0, "--observations", "observations.jsonl")).ExitCode);
    }

    [Fact]
    public async Task FileOverTheSizeLimit()
    {
        // Blank lines are valid observations, so only the size can be the reason.
        _repository.Write("observations.jsonl", new string('\n', (20 * 1024 * 1024) + 1));

        var (exitCode, output) = await EvaluateAsync("correct.trx", 0, "--observations", "observations.jsonl");

        Assert.Equal(2, exitCode);
        Assert.Contains("20 MiB", output);
    }

    private async Task AssertBlockedAsync(string trx, int testExitCode, params string[] reasons)
    {
        var (exitCode, output) = await EvaluateAsync(trx, testExitCode);

        Assert.Equal(1, exitCode);
        Assert.Equal(reasons, output.Split('\n').Where(line => line.StartsWith("    - ")).Select(line => line[6..].Trim()));
    }

    private async Task<(int ExitCode, string Output)> EvaluateAsync(string trx, int testExitCode, params string[] more)
    {
        using var output = new StringWriter();
        var exitCode = await Application.RunAsync(
            [
                "evaluate",
                "--criteria", "specs/reservations/criteria.json",
                "--links", "specs/reservations/links.json",
                "--trx", $"fixtures/trx/{trx}",
                "--exit-code", $"{testExitCode}",
                .. more,
            ],
            _repository.Root,
            output,
            output);
        return (exitCode, output.ToString());
    }
}
