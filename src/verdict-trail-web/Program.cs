using VerdictTrail.Workspace;
using VerdictTrail.Web;
using VerdictTrail.Web.Runs;
using VerdictTrail.Web.Components;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseStaticWebAssets();
builder.WebHost.ConfigureKestrel(options => LocalBinding.Apply(options, LocalBinding.Port));
builder.Services.AddHostFiltering(options => options.AllowedHosts = ["localhost", "127.0.0.1", "[::1]"]);
builder.Services.AddSingleton(Repository.Find(builder.Environment.ContentRootPath));
builder.Services.AddScoped<RunReader>();
builder.Services.AddScoped<ReviewSession>();
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
var app = builder.Build();
app.UseHostFiltering();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
