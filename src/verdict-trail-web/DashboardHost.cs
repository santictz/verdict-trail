using VerdictTrail.Web.Components;
using VerdictTrail.Web.Decisions;
using VerdictTrail.Web.Runs;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web;

/// <summary>The whole dashboard except the port, so tests can start it on a free one.</summary>
public static class DashboardHost
{
    public static WebApplication Build(WebApplicationOptions options, int port)
    {
        var builder = WebApplication.CreateBuilder(options);
        builder.WebHost.UseStaticWebAssets();
        builder.WebHost.ConfigureKestrel(kestrel => LocalBinding.Apply(kestrel, port));
        builder.Services.AddHostFiltering(filter => filter.AllowedHosts = ["localhost", "127.0.0.1", "[::1]"]);
        builder.Services.AddSingleton(Repository.Find(builder.Environment.ContentRootPath));
        builder.Services.AddScoped<RunReader>();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<DecisionStore>();
        builder.Services.AddScoped<HumanReview>();
        builder.Services.AddScoped<ReviewSession>();
        builder.Services.AddRazorComponents().AddInteractiveServerComponents();
        var app = builder.Build();
        app.UseHostFiltering();
        SameOrigin.Use(app);
        app.UseAntiforgery();
        app.MapStaticAssets();
        app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
        return app;
    }
}
