using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Configuration;

namespace VerdictTrail.Web;

/// <summary>Where the dashboard listens. The viewer is for this computer only.</summary>
public static class LocalBinding
{
    public const int Port = 5188;

    public static void Apply(KestrelServerOptions options, int port)
    {
        // The default host loads endpoints from the Kestrel section, so Kestrel__Endpoints__* would add
        // listeners next to ListenLocalhost. Configure keeps only the last configuration it receives:
        // replace that one with nothing so that no setting can add or reload an endpoint.
        options.Configure(new ConfigurationBuilder().Build(), reloadOnChange: false);
        options.ListenLocalhost(port);
    }
}
