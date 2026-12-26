using System.Net;
using Microsoft.AspNetCore.Builder;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Tests;

// scripts/check-dashboard.sh also checks the address the real server listens on.
public sealed class HostTests : IAsyncLifetime
{
    private readonly HttpClient client = new();
    private WebApplication app = null!;
    private int port;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => (app, port) =
        await LoopbackHost.StartAsync(free => DashboardHost.Build(new Repository(AppContext.BaseDirectory), free));

    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        await app.StopAsync(Token);
        await app.DisposeAsync();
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

    // NuGet tool 15
    [Fact]
    public void DoesNotReferenceTheCli() =>
        Assert.DoesNotContain(typeof(DashboardHost).Assembly.GetReferencedAssemblies(), reference => reference.Name == "verdict-trail");
}
