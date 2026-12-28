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
        Assert.Equal(Path.GetFullPath("/repository/specs/links..json"), new Repository("/repository").Resolve("specs/links..json"));

    [Fact]
    public void RefusesToReuseARunDirectory()
    {
        using var temporary = new TemporaryRepository();
        var repository = new Repository(temporary.Root);
        RunDirectory.Create(repository, "run-1", DateTimeOffset.UnixEpoch);

        Assert.Throws<ToolException>(() => RunDirectory.Create(repository, "run-1", DateTimeOffset.UnixEpoch));
    }

    // Run review 1
    [Fact]
    public void ResolvesInternalLinksAndRejectsEscapeAtEveryHop()
    {
        using var temp = new TemporaryRepository();
        using var outside = new TemporaryRepository();
        var repo = new Repository(temp.Root);
        temp.Write("data/value", "inside");
        outside.Write("value", "outside");
        Directory.CreateSymbolicLink(Path.Combine(temp.Root, "local"), "data");
        File.CreateSymbolicLink(Path.Combine(temp.Root, "valid"), "local/value");
        Assert.Equal("inside", repo.Read("valid").Text);

        Directory.CreateSymbolicLink(Path.Combine(temp.Root, "external"), outside.Root);
        File.CreateSymbolicLink(Path.Combine(temp.Root, "direct"), Path.Combine(outside.Root, "value"));
        File.CreateSymbolicLink(Path.Combine(temp.Root, "chain"), "external/value");
        File.CreateSymbolicLink(Path.Combine(temp.Root, "loop"), "loop");
        foreach (var path in new[] { "direct", "external/value", "chain", "loop" })
        {
            Assert.Throws<InvalidInputException>(() => repo.ReadIfExists(path));
        }
    }

    // Run review 1
    [Fact]
    public void ReportsARunFolderThatLeavesTheRepositoryWithoutListingIt()
    {
        using var temp = new TemporaryRepository();
        using var outside = new TemporaryRepository();
        temp.Write("artifacts/runs/good/evidence.json", "{}");
        outside.Write("evidence.json", "{}");
        Directory.CreateSymbolicLink(Path.Combine(temp.Root, "artifacts/runs/escape"), outside.Root);

        var found = new Repository(temp.Root).EvidencePaths().OrderBy(item => item.Path, StringComparer.Ordinal);

        Assert.Equal([("artifacts/runs/escape", "Cannot safely read this run folder."),
            ("artifacts/runs/good/evidence.json", null)], found);
    }
}
