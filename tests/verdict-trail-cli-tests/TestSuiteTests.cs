using static VerdictTrail.Cli.Tests.ApprovedChecksScenario;

namespace VerdictTrail.Cli.Tests;

/// <summary>
/// How a suite is asked for its report, in specs/verify/test-frameworks.md. A script stands in for the SDK.
/// <see cref="TestFrameworksTests"/> has the real frameworks.
/// </summary>
public sealed class TestSuiteTests : IAsyncLifetime
{
    private const string TestingPlatform = """{ "test": { "runner": "Microsoft.Testing.Platform" } }""";
    private const string Project = Suite + "Reservations.Api.Tests.csproj";
    private const string XunitLibrary = "xunit.v3.core.dll";
    private const string TrxLibrary = "Microsoft.Testing.Extensions.TrxReport.dll";
    private const string XunitOptions = "--report-xunit-trx --report-xunit-trx-filename results.trx";
    private const string TrxOptions = "--report-trx --report-trx-filename results.trx";
    private const string VsTestOptions = "--logger trx;LogFileName=results.trx";

    private ApprovedChecksScenario _scenario = null!;

    public async ValueTask InitializeAsync() => _scenario = await CreateAsync();

    public ValueTask DisposeAsync()
    {
        _scenario?.Dispose();
        return ValueTask.CompletedTask;
    }

    // Test frameworks 8
    [Theory]
    [InlineData(TestingPlatform, XunitOptions, XunitLibrary)]
    [InlineData(TestingPlatform, XunitOptions, XunitLibrary, TrxLibrary)]
    [InlineData(TestingPlatform, TrxOptions, TrxLibrary)]
    [InlineData("{}", VsTestOptions)]
    [InlineData("{}", VsTestOptions, TrxLibrary)]
    [InlineData("{}", VsTestOptions, XunitLibrary)]
    public async Task EachSuiteIsAskedInItsOwnWay(string globalJson, string options, params string[] libraries)
    {
        _scenario.Write("global.json", globalJson);
        Build(libraries);

        Assert.Equal(0, await Verify());

        var project = _scenario.InRepository(Project);
        var suite = globalJson == "{}" ? project : $"--project {project}";
        Assert.Equal($"test --no-build {suite} --results-directory {_scenario.Run} {options}", TestCall());
        Assert.Equal(["build", "msbuild", "test"], Calls().Select(call => call.Split(' ')[0]).Where(call => call != "--version"));
    }

    // Test frameworks 7
    [Theory]
    [InlineData(TestingPlatform, true)]
    [InlineData("""{ "test": { "runner": "microsoft.testing.PLATFORM" } }""", true)]
    [InlineData("/* a */ { \"test\": { // b\n\"runner\": \"Microsoft.Testing.Platform\" } }", true)]
    [InlineData("\ufeff{ \"test\": { \"runner\": \"Microsoft.Testing.Platform\" } }", true)]
    [InlineData("""{ "test": { "runner": "Microsoft.Testing.Platform", }, }""", true)]
    [InlineData("""{ "test": { "runner": "VSTest" } }""", false)]
    [InlineData("""{ "test": { "runner": 1 } }""", false)]
    [InlineData("""{ "test": {} }""", false)]
    [InlineData("""{ "test": 1 }""", false)]
    [InlineData("""{ "sdk": {} }""", false)]
    [InlineData("[]", false)]
    [InlineData(null, false)]
    public async Task GlobalJsonChoosesThePlatform(string? globalJson, bool isTestingPlatform)
    {
        if (globalJson is not null) _scenario.Write("global.json", globalJson);

        await ExpectPlatformAsync(isTestingPlatform);
    }

    // Test frameworks 7
    [Fact]
    public async Task OnlyTheNearestGlobalJsonFromTheRootCounts()
    {
        await File.WriteAllTextAsync(_scenario.PathOf("global.json"), TestingPlatform, TestContext.Current.CancellationToken);
        await ExpectPlatformAsync(isTestingPlatform: true);

        _scenario.Write("global.json", "{}");
        await ExpectPlatformAsync(isTestingPlatform: false);

        // The command can start in a folder of the repository, but the suite always starts in the root.
        _scenario.Write(Suite + "global.json", TestingPlatform);
        await ExpectPlatformAsync(isTestingPlatform: false, folder: Suite);
    }

    // Test frameworks 9
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ASuiteThatCannotWriteAReportDoesNotRun(bool withApproval)
    {
        _scenario.Write("global.json", TestingPlatform);
        Build();

        await ExpectStopAsync(withApproval, "Microsoft.Testing.Extensions.TrxReport");
    }

    // Test frameworks 9
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SeveralTargetFrameworksDoNotRun(bool withApproval)
    {
        _scenario.Builds("", "net9.0;net10.0");

        await ExpectStopAsync(withApproval, "net9.0;net10.0");
    }

    // Test frameworks 9
    [Theory]
    [InlineData("samples/All.sln", false)]
    [InlineData("samples/All.slnx", false)]
    [InlineData("samples/All.SLNF", false)]
    [InlineData("samples/Reservations.Api.Tests/All.slnx", true)]
    public async Task ASolutionIsNotASuite(string solution, bool withApproval)
    {
        _scenario.Write(solution, "solution");
        _scenario.Replace(Links, Project, solution);
        await _scenario.ApproveNow();

        await ExpectStopAsync(withApproval, "one project");
        Assert.DoesNotContain(Calls(), call => call.StartsWith("build", StringComparison.Ordinal));
    }

    // Test frameworks 9: what is wrong in the input comes first, with its own code.
    [Theory]
    [InlineData("../outside.sln", false)]
    [InlineData("samples/Missing.sln", false)]
    [InlineData(Suite + "Missing.sln", true)]
    public async Task ASolutionThatIsNotThereIsInvalidInput(string solution, bool withApproval)
    {
        _scenario.Replace(Links, Project, solution);

        Assert.Equal(2, withApproval ? await _scenario.Verify() : await Verify());

        Assert.DoesNotContain("one project", _scenario.Error);
    }

    // Test frameworks 9
    [Fact]
    public async Task AnInvalidApprovalComesBeforeASolution()
    {
        _scenario.Write(Suite + "All.slnx", "solution");
        _scenario.Replace(Links, Project, Suite + "Missing.csproj");
        await _scenario.ApproveNow();
        _scenario.Replace(Links, Suite + "Missing.csproj", Suite + "All.slnx");

        Assert.Equal(2, await _scenario.Verify());

        Assert.Contains("does not exist in the approved revision", _scenario.Error);
    }

    // Test frameworks 9
    [Theory]
    [InlineData("net10.0")]
    [InlineData(" net10.0; ")]
    public async Task OneFrameworkInThePluralPropertyIsAskedByItsName(string frameworks)
    {
        _scenario.Write("global.json", TestingPlatform);
        var assembly = Build(TrxLibrary);
        _scenario.Builds("", frameworks);
        _scenario.During("msbuild", $$"""
            case "$*" in *-p:TargetFramework=net10.0*) echo '{"Properties":{"TargetPath":"{{assembly}}","TargetFrameworks":"net10.0"} }'; exit 0;; esac
            """);

        Assert.Equal(0, await Verify());

        Assert.EndsWith(TrxOptions, TestCall());
        Assert.NotNull((string?)_scenario.Evidence["execution"]!["suiteAssemblySha256"]);
    }

    // Test frameworks 10
    [Fact]
    public async Task CodeThatDoesNotCompileStopsAndNamesTheLog()
    {
        _scenario.Write(Rule, "broken");
        _scenario.During("build", "echo 'the reason'");

        Assert.Equal(3, await Verify());

        Assert.Contains($"artifacts/runs/{Path.GetFileName(_scenario.Run)}/build.log", _scenario.Error);
        Assert.Contains("the reason", await File.ReadAllTextAsync(Path.Combine(_scenario.Run, "build.log"), TestContext.Current.CancellationToken));
        Assert.False(File.Exists(Path.Combine(_scenario.Run, "evidence.json")));
        Assert.DoesNotContain(Calls(), call => call.StartsWith("test", StringComparison.Ordinal));
    }

    // Test frameworks 10
    [Fact]
    public async Task TheDemoStopsWhenTheCodeDoesNotCompile()
    {
        _scenario.Write("fixtures/demo/links-missing-ac01.json",
            await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "fixtures/demo/links-missing-ac01.json"), TestContext.Current.CancellationToken));
        _scenario.Write(Rule, "broken");

        Assert.Equal(3, await _scenario.RunAsync("demo"));

        Assert.Contains("build.log", _scenario.Error);
    }

    // Test frameworks 10
    [Theory]
    [InlineData(TestingPlatform, "Microsoft.Testing.Platform", false)]
    [InlineData(TestingPlatform, "Microsoft.Testing.Platform", true)]
    [InlineData("{}", "VSTest", false)]
    [InlineData("{}", "VSTest", true)]
    public async Task ASuiteWithoutAReportSaysWhichPlatformItUsed(string globalJson, string platform, bool withApproval)
    {
        _scenario.Write("global.json", globalJson);
        Build(TrxLibrary);
        _scenario.During("test", "exit 5");

        Assert.Equal(3, withApproval ? await _scenario.Verify() : await Verify());

        Assert.Contains("exited with code 5 without a report", _scenario.Error);
        Assert.Contains($"{platform},", _scenario.Error);
        Assert.Contains("global.json", _scenario.Error);
        Assert.False(File.Exists(Path.Combine(_scenario.Run, "evidence.json")));
    }

    // Test frameworks 15
    [Theory]
    [InlineData(TestingPlatform, 8)]
    [InlineData("{}", 0)]
    public async Task AnEmptySuiteHasNoTests(string globalJson, int exitCode)
    {
        _scenario.Write("global.json", globalJson);
        Build(TrxLibrary);
        _scenario.During("test", $"""
            while [ "$1" != --results-directory ]; do shift; done
            cp '{Path.Combine(AppContext.BaseDirectory, "fixtures/trx/empty.trx")}' "$2/results.trx"
            exit {exitCode}
            """);

        Assert.Equal(1, await Verify());

        Assert.Contains("no-tests-discovered", _scenario.Reasons);
    }

    private Task<int> Verify() => _scenario.RunAsync("verify", "--criteria", Criteria, "--links", Links);

    /// <summary>Leaves these libraries next to the assembly of the suite.</summary>
    private string Build(params string[] libraries)
    {
        var folder = Directory.CreateDirectory(_scenario.PathOf("built")).FullName;
        foreach (var library in libraries) File.WriteAllText(Path.Combine(folder, library), "library");
        var assembly = Path.Combine(folder, "Suite.dll");
        File.WriteAllText(assembly, "suite");
        _scenario.Builds(assembly);
        return assembly;
    }

    private async Task ExpectPlatformAsync(bool isTestingPlatform, string folder = "")
    {
        Build(TrxLibrary);

        Assert.Equal(0, await _scenario.RunInAsync(folder, "verify", "--criteria", Criteria, "--links", Links));

        Assert.EndsWith(isTestingPlatform ? TrxOptions : VsTestOptions, TestCall());
    }

    private async Task ExpectStopAsync(bool withApproval, string message)
    {
        Assert.Equal(3, withApproval ? await _scenario.Verify() : await Verify());

        Assert.Contains(message, _scenario.Error);
        Assert.DoesNotContain(Calls(), call => call.StartsWith("test", StringComparison.Ordinal));
        Assert.All(_scenario.Runs, run => Assert.False(File.Exists(Path.Combine(run, "evidence.json"))));
    }

    private string TestCall() => Calls().Last(call => call.StartsWith("test ", StringComparison.Ordinal));

    private string[] Calls() => File.Exists(_scenario.PathOf("calls")) ? File.ReadAllLines(_scenario.PathOf("calls")) : [];
}
