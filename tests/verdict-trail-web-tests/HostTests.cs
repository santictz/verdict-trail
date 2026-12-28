using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Tests;

// scripts/check-dashboard.sh also checks the address the real server listens on.
public sealed class HostTests : IAsyncLifetime
{
    private readonly string shown = Directory.CreateTempSubdirectory("verdict-trail-shown-").FullName;
    private readonly HttpClient client = new();
    private WebApplication app = null!;
    private int port;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => (app, port) =
        await LoopbackHost.StartAsync(free => DashboardHost.Build(new Repository(shown), free));

    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        await app.StopAsync(Token);
        await app.DisposeAsync();
        TestFolder.Delete(shown);
    }

    [Theory]
    [InlineData("localhost", HttpStatusCode.OK)]
    [InlineData("127.0.0.1", HttpStatusCode.OK)]
    [InlineData("invalid.example", HttpStatusCode.BadRequest)]
    public async Task AnswersOnlyToLocalNames(string name, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{port}/");
        request.Headers.Host = name;

        using var response = await client.SendAsync(request, Token);

        Assert.Equal(expected, response.StatusCode);
    }

    // NuGet tool 20: these tests run inside this repository, which is not the one to show.
    [Fact]
    public void UsesTheRepositoryThatItReceives() =>
        Assert.Equal(shown, app.Services.GetRequiredService<Repository>().Root);

    // NuGet tool 23: the dashboard reads the files of the repository only through Workspace.
    [Fact]
    public void ReadsNoFileOnItsOwn() => Assert.Empty(CompiledCalls.FileReadsIn(typeof(DashboardHost).Assembly));

    // NuGet tool 29: these only ask if there is a link. TheseLookForALink does the same for the CLI and Workspace.
    [Fact]
    public void ReadsNoTargetOfALink() => Assert.Equal(
        ["DecisionStore.FindPath", "DecisionStore.FindPath"],
        CompiledCalls.CallersOf(typeof(DashboardHost).Assembly, CompiledCalls.ReadsALink));

    // NuGet tool 15
    [Fact]
    public void DoesNotReferenceTheCli() =>
        Assert.DoesNotContain(typeof(DashboardHost).Assembly.GetReferencedAssemblies(), reference => reference.Name == "verdict-trail");
}
