using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace VerdictTrail.Web.Tests;

// Run review spec, check 15. Rejecting a foreign Host header (HostTests) does not limit the socket:
// these tests start Kestrel for real and read the addresses it actually bound.
public class HostBindingTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("Kestrel:Endpoints:Extra:Url", "http://0.0.0.0:0")]
    [InlineData("Kestrel:Endpoints:Extra:Url", "http://[::]:0")]
    [InlineData("Kestrel:Endpoints:Extra:Url", "http://*:0")]
    [InlineData("urls", "http://0.0.0.0:0")]
    [InlineData("HTTP_PORTS", "0")]
    public async Task ListensOnlyOnLoopbackWhateverTheConfigurationSays(string? key, string? value)
    {
        var addresses = await BoundAddresses(key, value);

        Assert.NotEmpty(addresses);
        Assert.All(addresses, address => Assert.True(IsLoopback(address), $"{address} is not loopback"));
    }

    static async Task<IReadOnlyList<string>> BoundAddresses(string? key, string? value)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        if (key is not null) builder.Configuration[key] = value;
        builder.WebHost.ConfigureKestrel(options => LocalBinding.Apply(options, FreePort()));
        await using var app = builder.Build();
        await app.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            return [.. app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses];
        }
        finally
        {
            await app.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    // ListenLocalhost refuses port 0, so ask the system for a port that is free right now.
    internal static int FreePort()
    {
        using var probe = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }

    static bool IsLoopback(string address)
    {
        var host = new Uri(address.Replace("*", "0.0.0.0").Replace("+", "0.0.0.0")).Host.Trim('[', ']');
        return host == "localhost" || IPAddress.TryParse(host, out var ip) && IPAddress.IsLoopback(ip);
    }
}
