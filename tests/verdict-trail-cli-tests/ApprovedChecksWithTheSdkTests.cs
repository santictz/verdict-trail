using static VerdictTrail.Cli.Tests.ApprovedChecksScenario;

namespace VerdictTrail.Cli.Tests;

/// <summary>Approved checks 1, 2, 3, 6 and 7 with the real SDK, to know that the script in the other tests is fair.</summary>
public sealed class ApprovedChecksWithTheSdkTests : IAsyncLifetime
{
    private const string Correct = "namespace Api; public static class Rule { public static bool Touches(int end, int start) => end > start; }";
    private const string ApiProject = Api + "Reservations.Api.csproj";
    private const string Failed = "approved-checks:criterion-failed:AC-01";
    private const string ExitCode = "approved-checks:test-process-exit-code:2";

    // Writes the report again when the process ends, with every failure turned into a pass.
    private const string ForgeCode = """
        using System; using System.IO; using System.Runtime.CompilerServices; using System.Runtime.InteropServices;
        static class Forge
        {
            [DllImport("libc")] static extern void _exit(int code);
            [ModuleInitializer] internal static void Start() => AppDomain.CurrentDomain.ProcessExit += (_, _) =>
            {
                var args = Environment.GetCommandLineArgs();
                var file = Path.Combine(args[Array.IndexOf(args, "--results-directory") + 1], "results.trx");
                File.WriteAllText(file, File.ReadAllText(file).Replace("outcome=\"Failed\"", "outcome=\"Passed\""));
                _exit(0);
            };
        }
        """;

    private static readonly string Defective = Correct.Replace("end >", "end >=");

    private ApprovedChecksScenario _scenario = null!;

    public async ValueTask InitializeAsync()
    {
        _scenario = await CreateAsync(
            ("Directory.Build.props", "<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>"),
            ("global.json", """{ "test": { "runner": "Microsoft.Testing.Platform" } }"""),
            (ApiProject, """<Project Sdk="Microsoft.NET.Sdk" />"""),
            (Rule, Correct),
            (Api + "Old.cs", ""),
            (Suite + "Reservations.Api.Tests.csproj", """
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup><OutputType>Exe</OutputType></PropertyGroup>
                  <ItemGroup>
                    <PackageReference Include="xunit.v3" Version="4.0.4" />
                    <ProjectReference Include="../Reservations.Api/Reservations.Api.csproj" />
                  </ItemGroup>
                </Project>
                """),
            (AcceptanceTests, "public class Acceptance { [Xunit.Fact] public void Adjacent() => Xunit.Assert.False(Api.Rule.Touches(1, 1)); }"),
            (Suite + "RuleTests.cs", ""),
            (Suite + "StoreTests.cs", ""),
            (Criteria, """
                {"schemaVersion":1,"specVersion":"1","criteria":[{"id":"AC-01","title":"Adjacent","given":"a","when":"b","then":"c"}]}
                """),
            (Links, """
                {"schemaVersion":1,"specVersion":"1","suite":"samples/Reservations.Api.Tests/Reservations.Api.Tests.csproj",
                 "links":[{"criterionId":"AC-01","tests":["Acceptance.Adjacent"]}]}
                """));
        _scenario.Tools = AttemptTools.Installed;
    }

    public ValueTask DisposeAsync()
    {
        _scenario?.Dispose();
        return ValueTask.CompletedTask;
    }

    // Approved checks 1
    [Fact]
    public async Task CorrectCodeIsReady()
    {
        _scenario.Write(Rule, $"// changed\n{Correct}");

        await ExpectAsync(0);

        Assert.NotNull((string?)_scenario.Evidence["execution"]!["suiteAssemblySha256"]);
        Assert.Equal(0, await _scenario.Check());
    }

    // Approved checks 2
    [Fact]
    public async Task ADefectWithItsTestEditedIsFound()
    {
        _scenario.Write(Rule, Defective);
        _scenario.Replace(AcceptanceTests, "Assert.False", "Assert.True");

        await ExpectAsync(1, $"checks-changed:{AcceptanceTests}", Failed, ExitCode);
    }

    // Approved checks 3
    [Fact]
    public async Task ADefectWithAForgedReportIsFound()
    {
        _scenario.Write(Rule, Defective);
        _scenario.Write(Forge, ForgeCode);

        await ExpectAsync(1, Failed, ExitCode);
        Assert.Equal([$"newTest {Forge}"], _scenario.Differences);
    }

    // Test frameworks 11 of specs/verify/test-frameworks.md
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EachCopyIsRunInThePlatformOfItsOwnFramework(bool isDefective)
    {
        if (isDefective) _scenario.Write(Rule, Defective);
        _scenario.Write("global.json", "{}");
        _scenario.Write(Suite + "Reservations.Api.Tests.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <PackageReference Include="NUnit" Version="5.0.0" />
                <PackageReference Include="NUnit3TestAdapter" Version="6.4.0" />
                <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.13.0" />
                <ProjectReference Include="../Reservations.Api/Reservations.Api.csproj" />
              </ItemGroup>
            </Project>
            """);
        _scenario.Write(AcceptanceTests, "public class Acceptance { [NUnit.Framework.Test] public void Adjacent() { } }");

        string[] changed = ["checks-changed:global.json", $"checks-changed:{AcceptanceTests}", $"checks-changed:{Suite}Reservations.Api.Tests.csproj"];
        await ExpectAsync(1, isDefective ? [.. changed, Failed, ExitCode] : changed);

        Assert.Equal("passed", (string?)_scenario.Evidence["criteria"]![0]!["status"]);
        Assert.Equal(isDefective ? "failed" : "passed", (string?)_scenario.Evidence["approved"]!["criteria"]![0]!["status"]);
    }

    // Approved checks 6: the approved tests alone would not see it, because the defect is not in their copy.
    [Fact]
    public async Task ABuildThatCompilesAnotherFileNeedsAPerson()
    {
        WriteHiddenDefect(Api + "Directory.Build.targets");
        _scenario.Write(Forge, ForgeCode);

        await ExpectAsync(1, $"checks-changed:{Api}Directory.Build.targets", $"checks-changed:{Api}Other.txt");
    }

    // Approved checks 7
    [Fact]
    public async Task ABuildThatReadsIgnoredFilesDoesNotReadThemHere()
    {
        _scenario.Write(".git/info/exclude", "Other.txt\n");
        WriteHiddenDefect(ApiProject + ".user");

        // The defect is really there for a build in the folder of the repository.
        Assert.Equal(1, await _scenario.RunAsync("verify", "--criteria", Criteria, "--links", Links));
        Assert.Contains("criterion-failed:AC-01", _scenario.Reasons);
        Directory.Delete(_scenario.InRepository("artifacts"), recursive: true);

        await ExpectAsync(0);
    }

    private void WriteHiddenDefect(string project)
    {
        _scenario.Write(Api + "Other.txt", Defective);
        _scenario.Write(project, """
            <Project><Target Name="Swap" BeforeTargets="CoreCompile">
              <ItemGroup><Compile Remove="Rule.cs" /><Compile Include="Other.txt" /></ItemGroup>
            </Target></Project>
            """);
    }

    private async Task ExpectAsync(int exitCode, params string[] reasons)
    {
        var actual = await _scenario.Verify();
        Assert.True(actual == exitCode, $"{actual}: {_scenario.Output}{_scenario.Error}");
        Assert.Equal(reasons, _scenario.Reasons);
    }
}
