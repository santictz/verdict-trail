using System.Runtime.CompilerServices;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

public class ArchitectureTests
{
    [Fact]
    public void WorkspaceDependsOnlyOnCoreAndTheBaseClassLibrary()
    {
        var references = typeof(Repository).Assembly.GetReferencedAssemblies();

        // Win32Exception, thrown when a program cannot start, lives in Microsoft.Win32.Primitives on every platform.
        Assert.All(references, reference => Assert.True(
            reference.Name is "verdict-trail-core" or "Microsoft.Win32.Primitives"
                || reference.Name!.StartsWith("System.", StringComparison.Ordinal),
            reference.Name));
    }

    [Fact]
    public void OnlyTheCliCanStartProcessesThroughWorkspace()
    {
        var friends = typeof(ChildProcess).Assembly
            .GetCustomAttributes(typeof(InternalsVisibleToAttribute), inherit: false)
            .Cast<InternalsVisibleToAttribute>()
            .Select(attribute => attribute.AssemblyName);

        Assert.False(typeof(ChildProcess).IsPublic);
        Assert.Equal(["verdict-trail", "verdict-trail-cli-tests"], friends.Order(StringComparer.Ordinal));
    }

    // Frozen checks 14: a new public type could give the dashboard what only the CLI may do.
    [Fact]
    public void WorkspaceOffersOnlyWhatTheDashboardMayUse()
    {
        Assert.Equal(
            ["CheckedEvidence", "EvidenceChecker", "Repository", "SourceFile", "ToolException", "ToolFailure"],
            typeof(Repository).Assembly.GetExportedTypes().Select(type => type.Name).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(typeof(Application).Assembly.GetExportedTypes(), type => type.Namespace == typeof(Application).Namespace);
    }
}
