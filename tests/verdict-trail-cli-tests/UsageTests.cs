using System.Text.RegularExpressions;

namespace VerdictTrail.Cli.Tests;

/// <summary>NuGet tool 5 of specs/verify/nuget-tool.md, in a folder that is not a repository and in one that is.</summary>
public sealed class UsageTests : IDisposable
{
    private readonly TemporaryRepository _repository = new();
    private readonly string _outside = Directory.CreateTempSubdirectory("verdict-trail-outside-").FullName;
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    public void Dispose()
    {
        _repository.Dispose();
        Directory.Delete(_outside, recursive: true);
    }

    [Theory]
    [InlineData("--help", true)]
    [InlineData("--help", false)]
    [InlineData("-h", false)]
    [InlineData("help", false)]
    public async Task HelpIsNotAnError(string argument, bool isInside)
    {
        Assert.Equal(0, await Run(isInside, argument));

        Assert.StartsWith("Usage", _output.ToString());
        Assert.Contains("in any Git repository", _output.ToString());
        Assert.Empty(_error.ToString());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TheVersionIsTheOneOfThePackageWithoutTheCommit(bool isInside)
    {
        Assert.Equal(0, await Run(isInside, "--version"));

        Assert.Matches(@"^\d+\.\d+\.\d+(-[a-z]+\.\d+)?\r?\n$", _output.ToString());
        Assert.Empty(_error.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("unknown")]
    [InlineData("unknown --help")]
    [InlineData("--Version")]
    [InlineData("--version extra")]
    [InlineData("--help extra")]
    [InlineData("-h --version")]
    [InlineData("help verify")]
    [InlineData("verify --help")]
    [InlineData("demo --help")]
    [InlineData("dashboard --help")]
    public async Task AnythingElseIsAnErrorEverywhere(string commandLine)
    {
        foreach (var isInside in new[] { true, false })
        {
            Assert.Equal(2, await Run(isInside, commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries)));
            Assert.Empty(_output.ToString());
            Assert.StartsWith("Usage", _error.ToString());
            _error.GetStringBuilder().Clear();
        }
    }

    private Task<int> Run(bool isInside, params string[] arguments) =>
        Application.RunAsync(arguments, isInside ? _repository.Root : _outside, _output, _error);

    // PackageTests runs the examples of the readme of the package, so the ones of the guide have to be the same.
    [Fact]
    public void TheGuideHasTheExamplesOfThePackage()
    {
        var guide = Read("docs/user-guide.md");
        string[] examples = [.. Regex.Matches(Read("src/verdict-trail-cli/package-readme.md"), "```(json|text)\n.*?```", RegexOptions.Singleline)
            .Select(match => match.Value)];

        Assert.Equal(3, examples.Length);
        Assert.All(examples, example => Assert.Contains(example, guide));

        static string Read(string path) => File.ReadAllText(Path.Combine(InstalledTool.Sources, path)).ReplaceLineEndings("\n");
    }
}
