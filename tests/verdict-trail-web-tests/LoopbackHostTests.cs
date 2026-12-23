using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace VerdictTrail.Web.Tests;

// Another test process can take the port between the moment it is chosen and the moment the host binds it.
public class LoopbackHostTests
{
    [Fact]
    public async Task APortTakenInTheMeantimeIsReplaced()
    {
        using var other = Listen();
        using var free = Listen();
        var ports = new Queue<int>([Port(other), Port(free)]);
        free.Stop();

        var (app, port) = await LoopbackHost.StartAsync(Build, ports.Dequeue);
        await using var _ = app;

        Assert.NotEqual(Port(other), port);
        Assert.Empty(ports);
    }

    [Fact]
    public async Task APortThatIsAlwaysTakenStillFails()
    {
        using var other = Listen();
        await Assert.ThrowsAsync<IOException>(() => LoopbackHost.StartAsync(Build, () => Port(other)));
    }

    private static TcpListener Listen()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return listener;
    }

    private static int Port(TcpListener listener) => ((IPEndPoint)listener.LocalEndpoint).Port;

    private static WebApplication Build(int port)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options => LocalBinding.Apply(options, port));
        return builder.Build();
    }
}
