using static VerdictTrail.Cli.Tests.ApprovedChecksScenario;

namespace VerdictTrail.Cli.Tests;

/// <summary>"Files and the first run" of specs/verify/nuget-tool.md. A script stands in for the SDK.</summary>
public sealed class FirstRunTests : IAsyncLifetime
{
    private const string VerifyWithApproval = "verify --approval";
    private const string Trx = "fixtures/trx/correct.trx";
    private const string DemoLinks = "fixtures/demo/links-missing-ac01.json";

    private ApprovedChecksScenario _scenario = null!;

    public static TheoryData<string> Commands => ["verify", VerifyWithApproval, "evaluate", "demo"];

    public static MatrixTheoryData<string, string, bool> Files => new(
        ["bin/Rules.cs", $"{Api}obj/Rules.cs", $"{Api}artifacts/Rules.cs", $"{Api}Rules.cs"],
        ["new", "new before", "followed", "deleted"],
        [false, true]);

    public static MatrixTheoryData<string, string, bool> FoldersThatAreLinks => new(
        ["verify", VerifyWithApproval, "evaluate", "demo"], ["artifacts", "artifacts/runs"], [false, true]);

    public async ValueTask InitializeAsync() => _scenario = await CreateWithTheDemoAsync();

    public ValueTask DisposeAsync()
    {
        _scenario?.Dispose();
        return ValueTask.CompletedTask;
    }

    // NuGet tool 2
    [Theory]
    [MemberData(nameof(Commands))]
    public async Task WithoutTheThreeLinesNothingRuns(string command)
    {
        await Ignore("");

        await AssertStops(command, "/artifacts/", "bin/", "obj/");

        Assert.False(Path.Exists(_scenario.InRepository("artifacts")));
        Assert.False(File.Exists(_scenario.PathOf("calls")));
    }

    // NuGet tool 2: everything that the tool and the dashboard write, and not only the evidence.
    [Theory]
    [InlineData("/artifacts/runs/")]
    [InlineData("/artifacts/*.db")]
    [InlineData("*.json\n*.md\n*.log\n*.trx\n*.jsonl\n*.db")]
    [InlineData("/artifacts/*\n!/artifacts/decisions.db")]
    [InlineData("/artifacts/**\n!/artifacts/runs/\n!/artifacts/runs/*/\n!/artifacts/runs/*/results.trx")]
    public async Task IgnoringAPartIsNotEnough(string lines)
    {
        await Ignore(lines);

        await AssertStops("verify", "/artifacts/");
    }

    // NuGet tool 2: a file that somebody added is not ignored, whatever .gitignore says.
    [Fact]
    public async Task DecisionsThatGitFollowsAreNotIgnored()
    {
        _scenario.Write("artifacts/decisions.db", "");
        await _scenario.Git("add", "--force", "artifacts/decisions.db");

        await AssertStops("verify", "artifacts/decisions.db");
    }

    // NuGet tool 2: the line can be in any place that Git reads.
    [Fact]
    public async Task TheLineCanBeInTheSettingsOfTheClone()
    {
        await Ignore("");
        _scenario.Write(".git/info/exclude", "/artifacts/\n");

        Assert.Equal(0, await Run("verify"));
    }

    // NuGet tool 2
    [Theory]
    [InlineData("bin")]
    [InlineData("obj")]
    public async Task ABuildThatGitShowsStopsTheFirstRunAndNotTheNextOne(string folder)
    {
        await Ignore("/artifacts/");
        _scenario.During("build", $"mkdir -p {Api}{folder}; echo built > {Api}{folder}/api.dll");

        await AssertStops("verify", $"{Api}{folder}/api.dll", "'bin/'", "'obj/'");
        Assert.Equal(0, await Run("verify"));
    }

    // NuGet tool 7
    [Theory]
    [MemberData(nameof(Files))]
    public async Task AFileThatChangesDuringTheRunIsNamed(string path, string change, bool isDirty)
    {
        await Ignore("/artifacts/");
        Directory.CreateDirectory(Path.GetDirectoryName(_scenario.InRepository(path))!);
        if (change != "new") _scenario.Write(path, "before");
        if (change != "new" && change != "new before") await _scenario.Commit("more code");
        if (isDirty) _scenario.Write("other.txt", "a change from before");
        _scenario.During("test", change == "deleted" ? $"rm '{path}'" : $"echo changed > '{path}'");

        await AssertStops("verify", $"'{path}'");

        Assert.DoesNotContain("other.txt", _scenario.Error);
        Assert.Equal(path.Contains("bin/") || path.Contains("obj/"), _scenario.Error.Contains("'obj/'"));
    }

    // NuGet tool 7 and 8, with an approval too.
    [Fact]
    public async Task ASourceFileThatChangesWithAnApprovalIsNamed()
    {
        _scenario.During("test", $"echo changed > '{_scenario.InRepository(Rule)}'");

        await AssertStops(VerifyWithApproval, $"'{Rule}'");
    }

    // NuGet tool 7: with an approval the permission to execute is compared too, and the hash does not have it.
    [Fact]
    public async Task AFileThatOnlyChangesItsPermissionWithAnApprovalIsNamed()
    {
        _scenario.During("test", $"chmod 700 '{_scenario.InRepository(Rule)}'");

        await AssertStops(VerifyWithApproval, $"'{Rule}'");
    }

    // NuGet tool 7
    [Theory]
    [InlineData(3, "'a1', 'a2', 'a3'.")]
    [InlineData(5, "'a1', 'a2', 'a3' (5 in total).")]
    public async Task ThreePathsAreNamedAndTheRestAreCounted(int count, string expected)
    {
        _scenario.During("test", string.Join('\n', Enumerable.Range(1, count).Select(number => $"echo new > a{number}")));

        await AssertStops("verify", expected);
    }

    // NuGet tool 7: a name cannot write a line of its own in the output.
    [Fact]
    public async Task ANameIsShownInOneLine()
    {
        _scenario.During("test", "echo new > \"$(printf 'a\\nb')\"");

        await AssertStops("verify", @"'a\u000ab'");
    }

    // NuGet tool 7: the commit is compared too, although the files are the same.
    [Theory]
    [InlineData("verify")]
    [InlineData(VerifyWithApproval)]
    public async Task ACommitDuringTheRunStopsIt(string command)
    {
        _scenario.During("test", $"git -C '{_scenario.Root}' -c user.name=Test -c user.email=test@example.invalid -c commit.gpgsign=false commit --quiet --allow-empty -m other");

        await AssertStops(command, "commit");
    }

    // NuGet tool 9
    [Theory]
    [InlineData("verify")]
    [InlineData(VerifyWithApproval)]
    [InlineData("evaluate")]
    public async Task WithoutACommitItAsksForOne(string command)
    {
        await _scenario.Git("checkout", "--quiet", "--orphan", "empty");

        await AssertStops(command, "first commit");

        Assert.False(Path.Exists(_scenario.InRepository("artifacts")));
    }

    // NuGet tool 9
    [Fact]
    public async Task CheckAlsoAsksForTheFirstCommit()
    {
        await Run("verify");
        await _scenario.Git("checkout", "--quiet", "--orphan", "empty");

        Assert.Equal(3, await _scenario.Check());
        Assert.Contains("first commit", _scenario.Error);
    }

    // NuGet tool 9
    [Theory]
    [InlineData(Criteria)]
    [InlineData(DemoLinks)]
    [InlineData(Suite + "Reservations.Api.Tests.csproj")]
    public async Task TheDemoNeedsTheSampleOfThisRepository(string missing)
    {
        _scenario.Delete(missing);

        Assert.Equal(2, await Run("demo"));

        Assert.Contains("https://github.com/santictz/verdict-trail", _scenario.Error);
        Assert.Empty(_scenario.Output);
        Assert.Empty(_scenario.Runs);
    }

    // NuGet tool 18
    [Theory]
    [MemberData(nameof(FoldersThatAreLinks))]
    public async Task ALinkInTheFoldersOfTheToolIsRefused(string command, string link, bool isInside)
    {
        var target = Directory.CreateDirectory(isInside ? _scenario.InRepository("bin/target") : _scenario.PathOf("outside")).FullName;
        Directory.CreateDirectory(Path.GetDirectoryName(_scenario.InRepository(link))!);
        Directory.CreateSymbolicLink(_scenario.InRepository(link), target);

        await AssertStops(command, $"'{link}'", "link");

        Assert.Empty(Directory.GetFileSystemEntries(target));
    }

    // NuGet tool 18
    [Theory]
    [MemberData(nameof(Commands))]
    public async Task AFolderThatCannotBeWrittenIsNamedAndCheckStillWorks(string command)
    {
        Assert.SkipWhen(Environment.IsPrivilegedProcess, "An administrator can write anywhere.");
        Assert.Equal(0, await Run("verify"));
        var evidence = _scenario.EvidencePath;
        await _scenario.Shell("chmod 555 artifacts artifacts/runs");
        try
        {
            await AssertStops(command, "'artifacts/runs'", "written");
            Assert.Equal(0, await _scenario.RunAsync("check", "--evidence", evidence));
        }
        finally
        {
            await _scenario.Shell("chmod 755 artifacts artifacts/runs");
        }
    }

    internal static Task<int> Run(ApprovedChecksScenario scenario, string command) => command switch
    {
        "demo" => scenario.RunAsync("demo"),
        "evaluate" => scenario.RunAsync("evaluate", "--criteria", Criteria, "--links", Links, "--trx", Trx),
        VerifyWithApproval => scenario.Verify(),
        _ => scenario.RunAsync("verify", "--criteria", Criteria, "--links", Links),
    };

    internal static Task<ApprovedChecksScenario> CreateWithTheDemoAsync() =>
        CreateAsync((Trx, Shared(Trx)), (DemoLinks, Shared(DemoLinks)));

    private static string Shared(string path) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, path));

    private Task<int> Run(string command) => Run(_scenario, command);

    private async Task AssertStops(string command, params string[] words)
    {
        var exitCode = await Run(command);

        Assert.True(exitCode == ExitCodes.ToolError, $"{exitCode}: {_scenario.Output}{_scenario.Error}");
        Assert.All(words, word => Assert.Contains(word, _scenario.Error));
    }

    // With the approval on the same revision, so that the only thing missing is the line.
    private async Task Ignore(string lines)
    {
        _scenario.Write(".gitignore", $"{lines}\n");
        await _scenario.ApproveNow();
    }
}
