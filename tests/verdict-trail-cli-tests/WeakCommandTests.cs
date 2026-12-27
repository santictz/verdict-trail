namespace VerdictTrail.Cli.Tests;

public sealed class WeakCommandTests
{
    // Weak tests 9, 14. No SDK invocation or result folder for an invalid tool.
    [Theory]
    [InlineData(null)]
    [InlineData("5.1.0")]
    [InlineData("5.2.0-beta.1")]
    [InlineData("6.0.0-preview.1")]
    [InlineData("6.0.0")]
    public async Task RequiresStableLocalTool(string? version)
    {
        using var repo = new TemporaryRepository();
        repo.Write("samples/Reservations.Api.Tests/Reservations.Api.Tests.csproj", "");
        if (version != null)
            repo.Write("dotnet-tools.json", System.Text.Json.JsonSerializer.Serialize(new
            {
                tools = new Dictionary<string, object> { ["dotnet-stryker"] = new { version } }
            }));
        var error = new StringWriter();
        Assert.Equal(3, await Application.RunAsync(
            ["weak-tests", "--criteria", "specs/reservations/criteria.json", "--links", "specs/reservations/links.json"],
            repo.Root, TextWriter.Null, error));
        Assert.Contains("dotnet-stryker", error.ToString());
        Assert.False(Directory.Exists(Path.Combine(repo.Root, "artifacts")));
    }
}
