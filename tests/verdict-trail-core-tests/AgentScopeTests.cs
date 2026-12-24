using System.Text;

namespace VerdictTrail.Core.Tests;

/// <summary>The rules of specs/agent-workflow/frozen-checks.md that need no repository.</summary>
public class AgentScopeTests
{
    private const string Revision = "0123456789abcdef0123456789abcdef01234567";

    // Frozen checks 8
    [Theory]
    [InlineData("samples")]
    [InlineData("/samples/")]
    [InlineData("samples//Api/")]
    [InlineData("samples\\\\Api/")]
    [InlineData("./")]
    [InlineData("samples/../src/")]
    [InlineData("samples/.git/")]
    [InlineData("samples/.GIT/")]
    [InlineData("samples/Bin/")]
    [InlineData("obj/")]
    [InlineData("artifacts/")]
    [InlineData("Artifacts/runs/")]
    [InlineData("samples /")]
    [InlineData("samples/\\n")]
    [InlineData("")]
    public void AFolderThatIsNotPlainIsRefused(string path)
    {
        Assert.StartsWith("approval: ", Assert.Throws<InvalidInputException>(() => Scope([path])).Message);
        Assert.StartsWith("protected paths: ", Assert.Throws<InvalidInputException>(() => Scope(["a/"], [path])).Message);
    }

    // Frozen checks 8
    [Theory]
    [InlineData("samples/Tests/")]
    [InlineData("samples/")]
    [InlineData("samples/Tests/Faults/")]
    [InlineData("SAMPLES/tests/")]
    [InlineData("Samples/")]
    public void AProtectedPathCannotBeAllowed(string allowed)
    {
        var error = Assert.Throws<InvalidInputException>(() => Scope(["other/", allowed], ["specs/", "samples/Tests/"]));

        Assert.Contains("samples/Tests/", error.Message);
    }

    [Fact]
    public void ANameThatOnlyStartsTheSameIsAnotherFolder() =>
        Assert.Equal(Revision, Scope(["samples/Api/"], ["samples/Api.Tests/"]).ApprovedRevision);

    // Frozen checks 4: both sides of a change count, whatever Git calls it.
    [Theory]
    [InlineData("100644", "100644", true)]
    [InlineData("000000", "100644", true)]
    [InlineData("100644", "000000", true)]
    [InlineData("100755", "100644", false)]
    [InlineData("100755", "000000", false)]
    [InlineData("000000", "100755", false)]
    [InlineData("120000", "100644", false)]
    [InlineData("100644", "160000", false)]
    public void OnlyRegularFilesAreInScope(string before, string after, bool allowed) =>
        Assert.Equal(allowed, Scope(["api/"]).FindProblems([new TreeChange(before, after, "api/a.cs"u8.ToArray())]).Count == 0);

    // Frozen checks 4
    [Theory]
    [InlineData("api/a.cs", true)]
    [InlineData("api/a.sql", true)]
    [InlineData("api/binary/a.cs", true)]
    [InlineData("api/bin.cs", true)]
    [InlineData("api/ñandú.cs", true)]
    [InlineData("api/a.CS", false)]
    [InlineData("api/a.csx", false)]
    [InlineData("api/a", false)]
    [InlineData("api/x/OBJ/a.cs", false)]
    [InlineData("api", false)]
    [InlineData("other/api/a.cs", false)]
    [InlineData("api/../src/a.cs", false)]
    [InlineData("api/./a.cs", false)]
    [InlineData("api//a.cs", false)]
    [InlineData("api/.git/a.cs", false)]
    [InlineData("api/.GIT/a.cs", false)]
    public void TheNameDecidesToo(string path, bool allowed) =>
        Assert.Equal(allowed, Problems(Encoding.UTF8.GetBytes(path)).Count == 0);

    // Frozen checks 6
    [Theory]
    [InlineData("x\u007f", @"x\u007f")]
    [InlineData("x\u0085", @"x\u0085")]
    [InlineData("x\u202e", @"x\u202e")]
    [InlineData("x\u2028", @"x\u2028")]
    [InlineData("x\U000e0041", @"x\udb40\udc41")]
    [InlineData("ñ😀", "ñ😀")]
    public void InvisibleCharactersAreWrittenOut(string path, string printed) =>
        Assert.Equal([$"checks-changed:{printed}"], Problems(Encoding.UTF8.GetBytes(path)));

    // Frozen checks 6: decoded in the usual way, these are all the same text.
    [Fact]
    public void InvalidBytesStayDifferent() => Assert.Equal(
        [@"checks-changed:\xe2\x82", @"checks-changed:\xfe", @"checks-changed:\xff"],
        Scope(["api/"]).FindProblems(new byte[][] { [0xff], [0xe2, 0x82], [0xfe] }.Select(path => new TreeChange("100644", "100644", path))));

    private static IReadOnlyList<string> Problems(byte[] path) =>
        Scope(["api/"]).FindProblems([new TreeChange("100644", "100644", path)]);

    private static AgentScope Scope(string[] allowed, string[]? protectedPaths = null) => AgentScope.Parse(
        $$"""{"schemaVersion":1,"approvedRevision":"{{Revision}}","allowedPaths":[{{Quote(allowed)}}]}""",
        $$"""{"schemaVersion":1,"protectedPaths":[{{Quote(protectedPaths ?? ["specs/"])}}]}""");

    private static string Quote(string[] paths) => string.Join(',', paths.Select(path => $"\"{path}\""));
}
