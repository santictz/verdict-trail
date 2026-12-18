namespace VerdictTrail.Core.Tests;

public class ArchitectureTests
{
    [Fact]
    public void CoreDependsOnlyOnTheBaseClassLibrary()
    {
        var references = typeof(InvalidInputException).Assembly.GetReferencedAssemblies();

        Assert.All(references, reference => Assert.StartsWith("System.", reference.Name));
        Assert.DoesNotContain(references, reference => reference.Name!.StartsWith("System.Net", StringComparison.Ordinal));
    }
}
