using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;

namespace VerdictTrail.Web.Tests;

/// <summary>Starts a host on a real loopback port.</summary>
internal static class LoopbackHost
{
    /// <param name="choosePort">Tests of this class choose the port. The rest take a free one.</param>
    public static async Task<(WebApplication App, int Port)> StartAsync(
        Func<int, WebApplication> build, Func<int>? choosePort = null)
    {
        var port = (choosePort ?? FreePort)();
        var app = build(port);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return (app, port);
    }

    // ListenLocalhost refuses port 0, so ask the system for a port that is free right now.
    private static int FreePort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }
}
