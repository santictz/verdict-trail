using System.Runtime.CompilerServices;
using SpecProof.Workspace;

namespace SpecProof.Cli.Tests;

public class ArchitectureTests
{
    [Fact]
    public void WorkspaceDependsOnlyOnCoreAndTheBaseClassLibrary()
    {
        var references = typeof(Repository).Assembly.GetReferencedAssemblies();

        // Win32Exception, thrown when a program cannot start, lives in Microsoft.Win32.Primitives on every platform.
        Assert.All(references, reference => Assert.True(
            reference.Name is "SpecProof.Core" or "Microsoft.Win32.Primitives"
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
        Assert.Equal(["SpecProof.Cli.Tests", "specproof"], friends.Order(StringComparer.Ordinal));
    }
}
