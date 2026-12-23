using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Connections;

namespace VerdictTrail.Web.Tests;

/// <summary>
/// Starts a host on a real loopback port. A port is only known to be free until something else takes it, so if that
/// happens before the host binds it, this chooses another one.
/// </summary>
internal static class LoopbackHost
{
    private const int Attempts = 5;

    /// <param name="choosePort">Tests of this class choose the port. The rest take a free one.</param>
    public static async Task<(WebApplication App, int Port)> StartAsync(
        Func<int, WebApplication> build, Func<int>? choosePort = null)
    {
        for (var attempt = 1; ; attempt++)
        {
            var port = (choosePort ?? FreePort)();
            var app = build(port);
            try
            {
                await app.StartAsync(TestContext.Current.CancellationToken);
                return (app, port);
            }
            catch (Exception error)
            {
                await app.DisposeAsync();
                if (error is not IOException { InnerException: AddressInUseException } || attempt == Attempts) throw;
            }
        }
    }

    // ListenLocalhost refuses port 0, so ask the system for a port that is free right now.
    public static int FreePort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }
}
