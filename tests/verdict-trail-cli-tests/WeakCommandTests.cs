namespace VerdictTrail.Cli.Tests;

public sealed class WeakCommandTests
{
    // Weak tests 9, 14. No SDK invocation or result folder for an invalid tool.
    [Theory]
    [InlineData(null)]
    [InlineData("5.1.0")]
    [InlineData("5.2.0-beta.1")]
    [InlineData("6.0.0-preview.1")]
    [InlineData("6.0.0")]
    public async Task RequiresStableLocalTool(string? version)
    {
        using var repo = new TemporaryRepository();
        repo.Write("samples/Reservations.Api.Tests/Reservations.Api.Tests.csproj", "");
        if (version != null)
            repo.Write("dotnet-tools.json", System.Text.Json.JsonSerializer.Serialize(new
            {
                tools = new Dictionary<string, object> { ["dotnet-stryker"] = new { version } }
            }));
        var error = new StringWriter();
        Assert.Equal(3, await Application.RunAsync(
            ["weak-tests", "--criteria", "specs/reservations/criteria.json", "--links", "specs/reservations/links.json"],
            repo.Root, TextWriter.Null, error));
        Assert.Contains("dotnet-stryker", error.ToString());
        Assert.False(Directory.Exists(Path.Combine(repo.Root, "artifacts")));
    }

    private const string Manifest = """
        {"version":1,"isRoot":true,"tools":{"dotnet-stryker":{"version":"5.2.0","commands":["dotnet-stryker"]}}}
        """;
    private static readonly string[] Args = ["weak-tests","--criteria", ApprovedChecksScenario.Criteria,"--links", ApprovedChecksScenario.Links];

    // Weak tests 9 and 15
    [Theory]
    [InlineData(".config/dotnet-tools.json")]
    [InlineData("samples/global.json")]
    [InlineData("samples/.config/dotnet-tools.json")]
    [InlineData("samples/Reservations.Api.Tests/dotnet-tools.json")]
    public async Task RejectsShadowingBeforeRunning(string name)
    {
        using var s = await ApprovedChecksScenario.CreateAsync(("dotnet-tools.json", Manifest), (name, Manifest));
        Assert.Equal(3, await s.RunAsync(Args));
        Assert.Contains(name, s.Error);
        Assert.False(File.Exists(s.PathOf("calls")));
        Assert.False(Directory.Exists(s.InRepository("artifacts")));
    }

    private static async Task<ApprovedChecksScenario> Scenario(params string[] projects)
    {
        var s = await ApprovedChecksScenario.CreateAsync(("dotnet-tools.json", Manifest));
        var items = projects.Select(project => new { FullPath = "$PWD/" + project });
        var json = System.Text.Json.JsonSerializer.Serialize(new { Properties = new { TargetFrameworks = "" }, Items = new { ProjectReference = items } });
        s.During("msbuild", $$"""
            if [ "$3" = "-getItem:ProjectReference" ]; then
                echo "$PWD" > "$here/copy"
                cat <<END
            {{json}}
            END
                exit 0
            fi
            """);
        return s;
    }

    // NuGet tool 24
    [Fact]
    public async Task TheHashAndTheCopyHaveToSeeTheSameCode()
    {
        using var s = await Scenario("A.csproj");
        s.SeenByTurns("Directory.Build.targets", "new", null);

        Assert.Equal(3, await s.RunAsync(Args));

        Assert.Contains("'Directory.Build.targets'", s.Error);
        Assert.False(File.Exists(s.PathOf("calls")));
    }

    // Weak tests 9, 10, 14
    [Theory]
    [InlineData("", null, 2)]
    [InlineData("", "A.csproj", 2)]
    [InlineData("A.csproj", "B.csproj", 2)]
    [InlineData("A.csproj,B.csproj", null, 2)]
    [InlineData("A.csproj,B.csproj", "C.csproj", 2)]
    [InlineData("A.csproj,other/A.csproj", "A.csproj", 3)]
    public async Task RejectsAmbiguousProjectsWithoutCreatingAFolder(string references, string? chosen, int code)
    {
        using var s = await Scenario(references.Split(',', StringSplitOptions.RemoveEmptyEntries));
        Assert.Equal(code, await s.RunAsync(chosen == null ? Args : [.. Args, "--project", chosen]));
        Assert.False(Directory.Exists(s.InRepository("artifacts")));
        Assert.False(Directory.Exists(File.ReadAllText(s.PathOf("copy")).Trim()));
    }

    // Weak tests 8, 10 and 14
    [Theory]
    [InlineData("restore")]
    [InlineData("build")]
    [InlineData("test")]
    [InlineData("tool")]
    public async Task FailedStepLeavesNoConclusion(string step)
    {
        using var s = await Scenario("A.csproj");
        s.During(step, "exit 9");
        Assert.Equal(3, await s.RunAsync(Args));
        var folder = Assert.Single(Directory.GetDirectories(s.InRepository("artifacts/weak-tests")));
        Assert.False(File.Exists(Path.Combine(folder,"report.md")));
        Assert.False(File.Exists(Path.Combine(folder,"weak-tests.json")));
        Assert.False(Directory.Exists(File.ReadAllText(s.PathOf("copy")).Trim()));
        Assert.Contains(step, File.ReadAllText(s.PathOf("calls")));
    }

    // Weak tests 8. Every criterion must own the whole method and pass first.
    [Theory]
    [InlineData("Failed")]
    [InlineData("NotExecuted")]
    [InlineData("Missing")]
    [InlineData("NoMethod")]
    [InlineData("ExtraCase")]
    [InlineData("NoLinks")]
    public async Task BrokenBaselineNamesTheCriterion(string problem)
    {
        using var s = await Scenario("A.csproj");
        var fixture = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures/trx/correct.trx"));
        const string method = "AdjacentBookingIsAccepted";
        var line = fixture.Split('\n').First(l => l.Contains(method));
        var changed = problem switch
        {
            "NoMethod" => fixture.Replace($"name=\"{method}\"", "name=\"\""),
            "Missing" => fixture.Replace(line, ""),
            "ExtraCase" => fixture.Replace(line, line + line.Replace(method, method + "(1)")),
            "NoLinks" => fixture,
            _ => fixture.Replace(line, line.Replace("Passed", problem))
        };
        if (problem == "NoLinks")
        {
            var links = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(s.InRepository(ApprovedChecksScenario.Links)))!;
            links["links"]!.AsArray().RemoveAt(0);
            s.Write(ApprovedChecksScenario.Links, links.ToJsonString());
        }
        File.WriteAllText(s.PathOf("changed.trx"), changed);
        s.During("test", """
            cp "$here/changed.trx" "$VERDICT_TRAIL_OBSERVATIONS_DIR/results.trx"
            exit 0
            """);
        Assert.Equal(3, await s.RunAsync(Args));
        Assert.Contains("AC-01", s.Error);
        Assert.DoesNotContain("tool restore", File.ReadAllText(s.PathOf("calls")));
    }

    // Weak tests 10, 14. Even a usable report cannot override a failed process or changed tree.
    [Theory]
    [InlineData("changed")]
    [InlineData("failed")]
    [InlineData("invalid")]
    public async Task RejectsResultsAfterRunning(string stop)
    {
        using var s = await Scenario("A.csproj");
        using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "fixtures/trx/correct.trx"));
        var results = Core.TrxReader.Read(stream);
        var report = new
        {
            schemaVersion = stop == "invalid" ? "1" : "2",
            testFiles = new { suite = new { tests = results.Select((t,i) => new { id = i.ToString(), name = t.Method }) } },
            files = new { source = new { source = "a", mutants = new[] { new
            {
                status = "Survived", @static = false, replacement = "b", coveredBy = new[] { "0" },
                location = new { start = new { line = 1, column = 1 }, end = new { line = 1, column = 2 } }
            } } } }
        };
        File.WriteAllText(s.PathOf("report"), System.Text.Json.JsonSerializer.Serialize(report));
        s.During("tool", $$"""
            if [ "$2" = restore ]; then exit 0; fi
            while [ "$1" != --output ]; do shift; done
            mkdir -p "$2/reports"
            cp "$here/report" "$2/reports/mutation-report.json"
            if [ "{{stop}}" = changed ]; then echo changed >> "$here/repository/README.md"; fi
            if [ "{{stop}}" = failed ]; then exit 9; fi
            exit 0
            """);
        Assert.Equal(3, await s.RunAsync(Args));
        Assert.Contains(stop switch { "changed" => "code changed", "invalid" => "schemaVersion", _ => "Stryker failed" }, s.Error);
        var folder = Assert.Single(Directory.GetDirectories(s.InRepository("artifacts/weak-tests")));
        Assert.True(File.Exists(Path.Combine(folder,"stryker-report.json")));
        Assert.False(File.Exists(Path.Combine(folder,"weak-tests.json")));
        Assert.False(File.Exists(Path.Combine(folder,"report.md")));
    }

    // Weak tests 15
    [Theory]
    [InlineData("artifacts")]
    [InlineData("artifacts/weak-tests")]
    [InlineData("visible")]
    public async Task UnsafeFolderStopsBeforeMsBuild(string path)
    {
        using var s = await Scenario("A.csproj");
        if (path == "visible") s.Write(".gitignore", "/artifacts/runs/\n/artifacts/decisions.db*\n");
        else
        {
            if (path.Contains('/')) Directory.CreateDirectory(s.InRepository("artifacts"));
            Directory.CreateSymbolicLink(s.InRepository(path), s.PathOf("outside"));
        }
        Assert.Equal(3, await s.RunAsync(Args));
        Assert.Contains("artifacts", s.Error);
        Assert.False(File.Exists(s.PathOf("calls")));
    }

    // Weak tests 10. The fake runner waits for a child which would leave a marker if it survived.
    [Fact]
    public async Task TimeoutStopsTheWholeMutationRun()
    {
        using var s = await Scenario("A.csproj");
        s.Tools = s.Tools with { MutationTimeout = TimeSpan.FromSeconds(1) };
        s.During("tool", """
            if [ "$2" = restore ]; then exit 0; fi
            (sleep 2; touch "$here/survived") &
            echo "$!" > "$here/started"
            wait
            """);
        Assert.Equal(3, await s.RunAsync(Args));
        Assert.True(File.Exists(s.PathOf("started")));
        Assert.Contains("timed out", s.Error);
        await Task.Delay(1500, TestContext.Current.CancellationToken);
        Assert.False(File.Exists(s.PathOf("survived")));
        Assert.False(Directory.Exists(File.ReadAllText(s.PathOf("copy")).Trim()));
    }

    // Weak tests 9. A file ignored by Git cannot select a tool in the copy.
    [Fact]
    public async Task IgnoredManifestCannotSupplyAVersion()
    {
        using var s = await Scenario("A.csproj");
        await s.Git("rm", "--cached", "dotnet-tools.json");
        s.Write(".gitignore", "artifacts/\ndotnet-tools.json\n");
        Assert.Equal(3, await s.RunAsync(Args));
        Assert.Contains("dotnet-stryker", s.Error);
        Assert.False(File.Exists(s.PathOf("calls")));
    }

    // Weak tests 8. Display names alone are not keys for links with cases.
    [Fact]
    public void ACaseWithTheSameNameInAnotherMethodCannotEarnCredit()
    {
        var spec = Core.Specification.Parse("""
            {"schemaVersion":1,"specVersion":"1","criteria":[{"id":"AC","title":"t","given":"g","when":"w","then":"t"}]}
            """, """
            {"schemaVersion":1,"specVersion":"1","suite":"t.csproj","links":[{"criterionId":"AC","tests":[{"name":"N.A.Weak","cases":["valid"]}]}]}
            """);
        var trx = """
            <TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
              <Results>
                <UnitTestResult testId="a" testName="valid" outcome="Passed" />
                <UnitTestResult testId="b" testName="valid" outcome="Passed" />
              </Results>
              <TestDefinitions>
                <UnitTest id="a"><TestMethod className="N.A" name="Weak" /></UnitTest>
                <UnitTest id="b"><TestMethod className="N.B" name="Strong" /></UnitTest>
              </TestDefinitions>
            </TestRun>
            """;
        var file = new Workspace.SourceFile("results.trx", System.Text.Encoding.UTF8.GetBytes(trx));
        var methods = WeakCommand.LinkedMethods(spec, new(file, null, 0), out _);
        Assert.Equal(["N.A.Weak"], methods["AC"]);
    }

    // Weak tests 9. Only the inner build sees this conditional project reference.
    [Theory]
    [InlineData("net10.0", "tool restore")]
    [InlineData("net10.0;net9.0", "several target frameworks")]
    public async Task UsesTheTargetFrameworkOfTheSuite(string frameworks, string expected)
    {
        using var s = await Scenario();
        s.During("msbuild", $$$"""
            if [ "$3" = "-getItem:ProjectReference" ]; then
                case "$*" in
                  *-p:TargetFramework=net10.0*) echo '{"Items":{"ProjectReference":[{"FullPath":"'"$PWD"'/A.csproj"}]}}' ;;
                  *) echo '{"Properties":{"TargetFrameworks":"{{{frameworks}}}"},"Items":{"ProjectReference":[]}}' ;;
                esac
                exit 0
            fi
            """);
        Assert.Equal(3, await s.RunAsync(Args));
        Assert.Contains(expected, s.Error + File.ReadAllText(s.PathOf("calls")));
    }

    [Fact]
    public async Task RejectsSolutionBeforeStartingTheSdk()
    {
        using var s = await Scenario();
        s.Replace(ApprovedChecksScenario.Links, ".csproj", ".sln");
        s.Write(ApprovedChecksScenario.Suite + "Reservations.Api.Tests.sln", "");
        Assert.Equal(3, await s.RunAsync(Args));
        Assert.Contains("solution", s.Error);
        Assert.False(File.Exists(s.PathOf("calls")));
    }

    // Weak tests 15. Group write does not grant write access to the owner.
    [Fact]
    public async Task ChecksAccessForTheCurrentUser()
    {
        if (OperatingSystem.IsWindows()) return;
        using var s = await Scenario("A.csproj");
        var folder = Directory.CreateDirectory(s.InRepository("artifacts/weak-tests")).FullName;
        var original = Convert.ToString((int)File.GetUnixFileMode(folder), 8);
        try
        {
            await s.Shell("chmod g+w,u-w artifacts/weak-tests");
            try
            {
                File.WriteAllText(Path.Combine(folder, "probe"), "");
                Assert.Skip("The test process may override directory permissions.");
            }
            catch (UnauthorizedAccessException) { }
            Assert.Equal(3, await s.RunAsync(Args));
            Assert.False(File.Exists(s.PathOf("calls")));
        }
        finally
        {
            await s.Shell($"chmod {original} artifacts/weak-tests");
        }
    }

    // Weak tests 16
    [Fact]
    public void RelativeAndAbsoluteMutationsExcludeTheSameSpan()
    {
        var project = Path.Combine(Path.GetTempPath(), "project");
        var fault = new Core.Fault("Rule.cs", 1, 2, 7, "a + b", "a - b", "Not measured", [], []);
        Assert.Equal("!Rule.cs{2..7}", Stryker.Exclusion(project, fault));
        Assert.Equal("!Rule.cs{2..7}", Stryker.Exclusion(project, fault with { File = Path.Combine(project, fault.File) }));
    }
}
