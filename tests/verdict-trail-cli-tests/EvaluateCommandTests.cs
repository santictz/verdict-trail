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
}
