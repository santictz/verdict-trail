using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace VerdictTrail.Web.Tests;

// Another test process can take the port between the moment it is chosen and the moment the host binds it.
public class LoopbackHostTests
{
    private int built, dropped;

    [Fact]
    public async Task APortTakenInTheMeantimeIsReplaced()
    {
        using var other = Listen();
        var (app, port) = await LoopbackHost.StartAsync(free => Build(free),
            () => built == 0 ? Port(other) : LoopbackHost.FreePort());
        await using var started = app;

        Assert.NotEqual(Port(other), port);
        Assert.Equal(built - 1, dropped);
    }

    [Fact]
    public async Task APortThatIsAlwaysTakenStillFails()
    {
        using var other = Listen();
        var error = await Assert.ThrowsAsync<IOException>(() => LoopbackHost.StartAsync(port => Build(port), () => Port(other)));

        Assert.IsType<AddressInUseException>(error.InnerException);
        Assert.Equal((5, 5), (built, dropped));
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(InvalidOperationException))]
    public async Task AnyOtherFailureIsNotRetried(Type kind)
    {
        var failure = (Exception)Activator.CreateInstance(kind, "Another problem")!;
        var error = await Record.ExceptionAsync(() => LoopbackHost.StartAsync(port => Build(port, failure)));

        Assert.Same(failure, error);
        Assert.Equal((1, 1), (built, dropped));
    }

    private static TcpListener Listen()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return listener;
    }

    private static int Port(TcpListener listener) => ((IPEndPoint)listener.LocalEndpoint).Port;

    private WebApplication Build(int port, Exception? failure = null)
    {
        built++;
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddHostedService(_ => new Probe(failure, () => dropped++));
        builder.WebHost.ConfigureKestrel(options => LocalBinding.Apply(options, port));
        return builder.Build();
    }

    /// <summary>Fails when the host starts, if it has to, and tells when the host is disposed.</summary>
    private sealed class Probe(Exception? failure, Action onDispose) : IHostedService, IDisposable
    {
        public Task StartAsync(CancellationToken cancellationToken) =>
            failure is null ? Task.CompletedTask : Task.FromException(failure);

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public void Dispose() => onDispose();
    }
}
