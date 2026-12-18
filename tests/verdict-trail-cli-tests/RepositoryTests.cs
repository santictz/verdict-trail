using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

public class RepositoryTests
{
    [Theory]
    [InlineData("")]
    [InlineData("/etc/hosts")]
    [InlineData("../outside")]
    [InlineData("specs/../../outside")]
    [InlineData("specs\\..\\outside")]
    public void RefusesPathsThatCouldLeaveTheRepository(string path) =>
        Assert.Throws<InvalidInputException>(() => new Repository("/repository").Resolve(path));

    [Fact]
    public void ResolvesRelativePathsAgainstTheRoot() =>
        Assert.Equal("/repository/specs/links..json", new Repository("/repository").Resolve("specs/links..json"));

    [Fact]
    public void RefusesToReuseARunDirectory()
    {
        using var temporary = new TemporaryRepository();
        var repository = new Repository(temporary.Root);
        RunDirectory.Create(repository, "run-1", DateTimeOffset.UnixEpoch);

        Assert.Throws<ToolException>(() => RunDirectory.Create(repository, "run-1", DateTimeOffset.UnixEpoch));
    }
}
