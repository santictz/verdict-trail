using System.Net;
using System.Net.WebSockets;
using Microsoft.AspNetCore.Builder;

namespace VerdictTrail.Web.Tests;

// Decisions 12. The dashboard's own pipeline on a real socket: a page on another site must not reach it.
public sealed class OriginTests : IAsyncLifetime
{
    private readonly int port = HostBindingTests.FreePort();
    private readonly HttpClient client = new();
    private WebApplication app = default!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        app = DashboardHost.Build(new() { ApplicationName = "verdict-trail-web" }, port);
        await app.StartAsync(Token);
    }

    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        await app.StopAsync(TestContext.Current.CancellationToken);
        await app.DisposeAsync();
    }

    public static TheoryData<string> Foreign => new()
    {
        "https://attacker.example", "null", "http://127.0.0.1:{other}", "https://127.0.0.1:{port}",
        "http://localhost:{port}", "http://127.0.0.1:{port}.attacker.example", "http://127.0.0.1:{port}, https://attacker.example",
    };

    private string Fill(string origin) => origin.Replace("{port}", $"{port}").Replace("{other}", $"{port + 1}");

    private async Task<HttpStatusCode> SendAsync(HttpMethod method, string path, string? origin, string? accept = null)
    {
        using var request = new HttpRequestMessage(method, $"http://127.0.0.1:{port}{path}");
        if (origin is not null) request.Headers.TryAddWithoutValidation("Origin", origin);
        if (accept is not null) request.Headers.TryAddWithoutValidation("Accept", accept);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, Token);
        return response.StatusCode;
    }

    private async Task<HttpStatusCode> ConnectAsync(string origin)
    {
        using var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Origin", origin);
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

    [Theory]
    [MemberData(nameof(Foreign))]
    public async Task AForeignOriginIsRefusedOnEveryTransport(string template)
    {
        var origin = Fill(template);
        Assert.Equal(HttpStatusCode.Forbidden, await ConnectAsync(origin));
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(HttpMethod.Post, "/_blazor/negotiate?negotiateVersion=1", origin));
        // Server-sent events and long polling: opening, sending and closing.
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(HttpMethod.Get, "/_blazor?id=x", origin, "text/event-stream"));
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(HttpMethod.Get, "/_blazor?id=x", origin));
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(HttpMethod.Post, "/_blazor?id=x", origin));
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(HttpMethod.Delete, "/_blazor?id=x", origin));
        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(HttpMethod.Post, "/_BLAZOR/negotiate?negotiateVersion=1", origin));
    }

    [Fact]
    public async Task TheDashboardItselfStillConnects()
    {
        var own = $"http://127.0.0.1:{port}";
        Assert.Equal(HttpStatusCode.SwitchingProtocols, await ConnectAsync(own));
        Assert.Equal(HttpStatusCode.OK, await SendAsync(HttpMethod.Post, "/_blazor/negotiate?negotiateVersion=1", own));
        // Browsers leave Origin out of same-origin GET requests, which long polling uses.
        Assert.Equal(HttpStatusCode.OK, await SendAsync(HttpMethod.Post, "/_blazor/negotiate?negotiateVersion=1", null));
        Assert.Equal(HttpStatusCode.OK, await SendAsync(HttpMethod.Get, "/", null));
    }
}
