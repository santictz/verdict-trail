using System.Text.Json;

namespace VerdictTrail.Cli.Tests;

public sealed class EvaluateCommandTests : IDisposable
{
    private const string Specs = "--criteria specs/reservations/criteria.json --links specs/reservations/links.json";

    private readonly TemporaryRepository _repository = new();
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    public void Dispose() => _repository.Dispose();

    [Fact]
    public async Task NeverApprovesImportedEvidence()
    {
        Assert.Equal(1, await Run($"evaluate {Specs} --trx fixtures/trx/correct.trx --exit-code 0"));
        Assert.Equal(["evidence-not-bound-to-code"], SavedReasons());
    }

    [Fact]
    public async Task DoesNotAssumeASuccessfulExitCode()
    {
        Assert.Equal(1, await Run($"evaluate {Specs} --trx fixtures/trx/correct.trx"));
        Assert.Equal(["test-exit-code-unknown", "evidence-not-bound-to-code"], SavedReasons());
    }

    [Fact]
    public async Task PrintsExpectedAndObservedValues()
    {
        _repository.Write("observations.jsonl", """
            {"testId":"Reservations.Api.Tests.ReservationAcceptanceTests.AdjacentBookingIsAccepted","expected":"201","observed":"409"}
            """);

        await Run($"evaluate {Specs} --trx fixtures/trx/faulty.trx --exit-code 2 --observations observations.jsonl");

        var text = _output.ToString();
        Assert.Contains("AC-01  FAILED", text);
        Assert.Contains("expected 201, observed 409", text);
        Assert.Contains("AC-02  PASSED", text);
        Assert.Contains("IMPORTED", text);
        Assert.Contains("BLOCKED", text);
    }

    // Test frameworks 13 and 14 of specs/verify/test-frameworks.md
    [Fact]
    public async Task AReportOfAnotherFrameworkUsesTheNameForALink()
    {
        WriteSpecification("N.First.Same", "N.Second.Same");
        _repository.Write("observations.jsonl", """
            {"testId":"Same","expected":"bare","observed":"bare"}
            {"testId":"N.Second.Same","expected":"201","observed":"409"}
            """);

        Assert.Equal(1, await Run($"evaluate {Specs} --trx fixtures/trx/nunit-mtp.trx --exit-code 2 --observations observations.jsonl"));

        Assert.Equal(["criterion-failed:AC-02", "test-process-exit-code:2", "evidence-not-bound-to-code"], SavedReasons());
        Assert.Contains("AC-01  PASSED", _output.ToString());
        Assert.Contains("expected 201, observed 409", _output.ToString());
        // The output has no values of a test that passed, and the evidence does.
        Assert.DoesNotContain("bare", await File.ReadAllTextAsync(
            Path.Combine(_repository.Root, SavedEvidence()), TestContext.Current.CancellationToken));
    }

    // Test frameworks 6: an earlier version wrote this evidence, with the name that the report has.
    [Fact]
    public async Task OldEvidenceWithAShortNameDoesNotFollowFromItsFiles()
    {
        WriteSpecification("Same", "N.First.Same");
        await Run($"evaluate {Specs} --trx fixtures/trx/nunit-mtp.trx --exit-code 2");
        await _repository.CommitAllAsync();
        await EditEvidence(text => text
            .Replace("\"criterion-unverified:AC-01\",", "").Replace("\"unverified\"", "\"passed\"").Replace("\"missing\"", "\"passed\""));

        Assert.Equal(1, await Run($"check --evidence {SavedEvidence()}"));
        Assert.Contains("evidence-tampered-or-corrupt", _output.ToString());
    }

    // Test frameworks 5 and 6
    [Fact]
    public async Task OldEvidenceWithResultsInsideOthersCannotBeRead()
    {
        await Run($"evaluate {Specs} --trx fixtures/trx/correct.trx --exit-code 0");
        await _repository.CommitAllAsync();
        var trx = Path.Combine(_repository.Root, "fixtures/trx/correct.trx");
        var before = Hash(trx);
        var report = await File.ReadAllTextAsync(trx, TestContext.Current.CancellationToken);
        _repository.Write("fixtures/trx/correct.trx", report.Replace("<Results>", """<Results><UnitTestResult testName="N.T.A" outcome="Passed"><InnerResults /></UnitTestResult>"""));
        await EditEvidence(text => text.Replace(before, Hash(trx)));

        Assert.Equal(2, await Run($"check --evidence {SavedEvidence()}"));
        Assert.Contains("InnerResults", _error.ToString());

        static string Hash(string path) => Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("unknown")]
    [InlineData("evaluate")]
    [InlineData("evaluate --nope x")]
    [InlineData("evaluate --trx")]
    [InlineData($"evaluate {Specs} --trx missing.trx")]
    [InlineData($"evaluate {Specs} --trx ../correct.trx")]
    [InlineData($"evaluate {Specs} --trx fixtures/trx/doctype.trx")]
    [InlineData($"evaluate {Specs} --trx fixtures/trx/correct.trx --exit-code zero")]
    public async Task ReportsInvalidInput(string commandLine)
    {
        Assert.Equal(2, await Run(commandLine));
        Assert.NotEmpty(_error.ToString());
    }

    private Task<int> Run(string commandLine) => Application.RunAsync(
        commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries), _repository.Root, _output, _error);

    private string?[] SavedReasons()
    {
        var file = Assert.Single(Directory.GetFiles(
            Path.Combine(_repository.Root, "artifacts"), "evidence.json", SearchOption.AllDirectories));
        using var document = JsonDocument.Parse(File.ReadAllText(file));
        var reasons = document.RootElement.GetProperty("decision").GetProperty("reasons");
        return [.. reasons.EnumerateArray().Select(reason => reason.GetString())];
    }

    private void WriteSpecification(string first, string second)
    {
        _repository.Write("specs/reservations/criteria.json", """
            {"schemaVersion":1,"specVersion":"1","criteria":[
              {"id":"AC-01","title":"t","given":"g","when":"w","then":"t"},{"id":"AC-02","title":"t","given":"g","when":"w","then":"t"}]}
            """);
        _repository.Write("specs/reservations/links.json", $$"""
            {"schemaVersion":1,"specVersion":"1","suite":"s.csproj",
             "links":[{"criterionId":"AC-01","tests":["{{first}}"]},{"criterionId":"AC-02","tests":["{{second}}"]}]}
            """);
    }

    private string SavedEvidence() => Path.GetRelativePath(_repository.Root, Assert.Single(
        Directory.GetFiles(Path.Combine(_repository.Root, "artifacts/runs"), "evidence.json", SearchOption.AllDirectories)));

    private async Task EditEvidence(Func<string, string> edit)
    {
        var path = Path.Combine(_repository.Root, SavedEvidence());
        var text = await File.ReadAllTextAsync(path);
        Assert.NotEqual(text, edit(text));
        await File.WriteAllTextAsync(path, edit(text));
    }
}
