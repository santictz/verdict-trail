using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>Starts the dashboard that the package has next to the CLI, as another process, and waits for it.</summary>
internal static class DashboardCommand
{
    /// <summary>What "dotnet" gives when a framework of the program is not installed. Unix keeps only the last byte.</summary>
    private const int FrameworkMissing = unchecked((int)0x80008096);

    public static async Task<int> RunAsync(string[] args, Repository repository, TextWriter output)
    {
        if (args.Length > 0) throw new InvalidInputException("'dashboard' takes no options.");

        var folder = Path.Combine(AppContext.BaseDirectory, "dashboard");
        var program = Path.Combine(folder, "verdict-trail-web.dll");
        if (!File.Exists(program))
        {
            throw new ToolException(
                "This build of the CLI does not have the dashboard. In a clone, run 'dotnet run --project src/verdict-trail-web'.");
        }

        var exitCode = await AttachedProcess.RunAsync(Dotnet(), [program, "--repository", repository.Root], folder);
        switch (exitCode)
        {
            case null:
                await output.WriteLineAsync("The dashboard stopped.");
                return 0;
            case FrameworkMissing or (FrameworkMissing & 0xFF):
                throw new ToolException(
                    "The dashboard needs the ASP.NET Core runtime 10 or later (Microsoft.AspNetCore.App), which is not installed.");
            default:
                throw new ToolException($"The dashboard ended by itself, with exit code {exitCode}.");
        }
    }

    /// <summary>The same .NET that runs this program, also when it is not in the PATH.</summary>
    private static string Dotnet()
    {
        var current = Environment.ProcessPath;
        return string.Equals(Path.GetFileNameWithoutExtension(current), "dotnet", StringComparison.OrdinalIgnoreCase)
            ? current!
            : Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
    }
}
