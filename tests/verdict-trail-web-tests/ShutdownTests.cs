using System.Net;
using System.Net.WebSockets;
using Microsoft.AspNetCore.Builder;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Tests;

public sealed class ShutdownTests : IAsyncLifetime
{
    private readonly string shown = Directory.CreateTempSubdirectory("verdict-trail-shown-").FullName;
    private WebApplication app = null!;
    private int port;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => (app, port) =
        await LoopbackHost.StartAsync(free => DashboardHost.Build(new Repository(shown), free));

    public async ValueTask DisposeAsync()
    {
        await app.StopAsync(Token);
        await app.DisposeAsync();
        TestFolder.Delete(shown);
    }

    // NuGet tool 14: a page connects again as soon as the dashboard closes its connection, while the port still answers.
    // That connection kept the program open for 30 seconds.
    [Fact]
    public async Task APageCannotConnectAgainWhileItEnds()
    {
        Assert.Equal(HttpStatusCode.SwitchingProtocols, await ConnectAsync());

        app.Lifetime.StopApplication();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, await ConnectAsync());
    }

    private async Task<HttpStatusCode> ConnectAsync()
    {
        using var socket = new ClientWebSocket();
        socket.Options.CollectHttpResponseDetails = true;
        try
        {
            await socket.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/_blazor"), Token);
        }
        catch (WebSocketException)
        {
            // The status says why.
        }

        return socket.HttpStatusCode;
    }
}
