using Microsoft.AspNetCore.Connections;
using VerdictTrail.Web;
using VerdictTrail.Workspace;

// In a clone the repository is the one of the current folder. The installed command finds it and passes it here, and keeps
// the input open while it lives.
Repository repository;
switch (args)
{
    case []:
        repository = Repository.Find(Directory.GetCurrentDirectory());
        break;
    case ["--repository", var root]:
        repository = new Repository(root);
        break;
    default:
        Console.Error.WriteLine("The dashboard takes no options.");
        return 2;
}

await using var app = DashboardHost.Build(repository, LocalBinding.Port);
var shown = app.Services.GetRequiredService<Repository>().Root;
app.Lifetime.ApplicationStarted.Register(
    () => Console.WriteLine($"Dashboard of {shown}: http://127.0.0.1:{LocalBinding.Port}/ (Ctrl+C to stop)"));
try
{
    await app.StartAsync();
}
catch (IOException exception) when (exception.InnerException is AddressInUseException)
{
    Console.Error.WriteLine($"The port {LocalBinding.Port} is already in use. Another dashboard may be open.");
    return 1;
}

if (args.Length > 0) StopWithTheInput(app.Lifetime);
await app.WaitForShutdownAsync();
return 0;

// Works on every system, and also when the command ends without a chance to say so.
// It gets the lifetime and not the application, which can already be disposed when the input closes.
static void StopWithTheInput(IHostApplicationLifetime lifetime) => new Thread(() =>
{
    while (Console.In.Read() >= 0) { }
    lifetime.StopApplication();
}) { IsBackground = true }.Start();
