namespace VerdictTrail.Cli.Tests;

public sealed class ReportTests : IDisposable
{
    private readonly TemporaryRepository _repository = new();

    public void Dispose() => _repository.Dispose();

    [Fact]
    public async Task IsWrittenNextToTheEvidence()
    {
        await EvaluateAsync();

        var report = ReadReport();
        Assert.Contains("## VerdictTrail: BLOCKED", report);
        Assert.Contains("| AC-01 | FAILED | Adjacent booking is accepted |", report);
        Assert.Contains("| AC-02 | PASSED | Overlapping booking is rejected |", report);
        Assert.Contains("- `criterion-failed:AC-01`", report);
        Assert.Contains("- `test-process-exit-code:2`", report);
        Assert.Contains("imported", report);
    }

    [Fact]
    public async Task IsAppendedToTheSummaryFile()
    {
        // GitHub gives an absolute path outside the repository, so this option accepts one.
        var summary = Path.Combine(_repository.Root, "summary.md");
        _repository.Write("summary.md", "previous step\n");

        await EvaluateAsync("--summary-file", summary);

        Assert.Equal("previous step\n" + ReadReport(), File.ReadAllText(summary));
    }

    [Fact]
    public async Task EscapesTextThatComesFromTheSpecification()
    {
        var path = Path.Combine(_repository.Root, "specs/reservations/criteria.json");
        _repository.Write(
            "specs/reservations/criteria.json",
            File.ReadAllText(path).Replace("Adjacent booking is accepted", "a | b <img src=x> [c](d) `e`\\nf"));

        await EvaluateAsync();

        Assert.Contains(@"| AC-01 | FAILED | a \| b \<img src=x\> \[c\](d) \`e\` f |", ReadReport());
    }

    private async Task EvaluateAsync(params string[] more)
    {
        using var output = new StringWriter();
        var exitCode = await Application.RunAsync(
            [
                "evaluate",
                "--criteria", "specs/reservations/criteria.json",
                "--links", "specs/reservations/links.json",
                "--trx", "fixtures/trx/faulty.trx",
                "--exit-code", "2",
                .. more,
            ],
            _repository.Root,
            output,
            output);
        Assert.True(exitCode == 1, output.ToString());
    }

    private string ReadReport() => File.ReadAllText(Assert.Single(
        Directory.GetFiles(Path.Combine(_repository.Root, "artifacts"), "report.md", SearchOption.AllDirectories)));
}
