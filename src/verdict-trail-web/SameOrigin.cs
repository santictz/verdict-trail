namespace VerdictTrail.Web;

/// <summary>Refuses connections to the interactive endpoint that a page on another site opens.</summary>
/// <remarks>
/// The browser reaches loopback for any site, and CORS does not cover WebSockets. The framework's own list of
/// allowed origins covers only WebSockets, and this must also cover the fallback transports.
/// Host filtering runs first, so the host compared here is always a local name. A request without Origin
/// goes on: browsers send it on every WebSocket and on every POST, and connecting needs one of them.
/// </remarks>
public static class SameOrigin
{
    public static void Use(IApplicationBuilder app) => app.Use((context, next) =>
    {
        var request = context.Request;
        var origin = request.Headers.Origin;
        if (!request.Path.StartsWithSegments("/_blazor") || origin.Count == 0
            || string.Equals(origin.ToString(), $"{request.Scheme}://{request.Host}", StringComparison.OrdinalIgnoreCase))
        {
            return next(context);
        }

        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    });
}
