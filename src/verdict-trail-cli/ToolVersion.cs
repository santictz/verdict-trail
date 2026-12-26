using System.Reflection;

namespace VerdictTrail.Cli;

/// <summary>The version of the package, which the SDK writes in the assembly as "0.3.0-preview.1+(commit)".</summary>
internal static class ToolVersion
{
    public static string Current { get; } = Full!.Split('+')[0];

    public static string? Full => typeof(ToolVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
}
