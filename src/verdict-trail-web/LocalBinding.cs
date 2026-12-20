using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace VerdictTrail.Web;

/// <summary>Where the dashboard listens. The viewer is for this computer only.</summary>
public static class LocalBinding
{
    public const int Port = 5188;

    public static void Apply(KestrelServerOptions options, int port) => options.ListenLocalhost(port);
}
