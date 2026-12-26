using VerdictTrail.Core;

namespace VerdictTrail.Cli.Tests;

/// <summary>The same command with the real SDK and a small solution, to know that the script in the other tests is fair.</summary>
public sealed class AttemptWithTheSdkTests : IAsyncLifetime
{
    private const string Rule = "namespace Api; public static class Rule { public static bool Touches(int end, int start) => end SIGN start; }";

    private AttemptScenario _scenario = null!;

    public async ValueTask InitializeAsync()
    {
        _scenario = await AttemptScenario.CreateAsync(
            ("Directory.Build.props", "<Project><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>"),
            ("global.json", """{ "test": { "runner": "Microsoft.Testing.Platform" } }"""),
            ("small.slnx", """
                <Solution>
                  <Project Path="samples/Reservations.Api/Reservations.Api.csproj" />
                  <Project Path="samples/Reservations.Api.Tests/Reservations.Api.Tests.csproj" />
                </Solution>
                """),
            ("samples/Reservations.Api/Reservations.Api.csproj", """<Project Sdk="Microsoft.NET.Sdk" />"""),
            (AttemptScenario.Program, Rule.Replace("SIGN", "<")),
            ("samples/Reservations.Api/Old.cs", ""),
            ("samples/Reservations.Api.Tests/Reservations.Api.Tests.csproj", """
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup><OutputType>Exe</OutputType></PropertyGroup>
                  <ItemGroup>
                    <PackageReference Include="xunit.v3" Version="4.0.4" />
                    <ProjectReference Include="../Reservations.Api/Reservations.Api.csproj" />
                  </ItemGroup>
                </Project>
                """),
            ("samples/Reservations.Api.Tests/AcceptanceTests.cs",
                "public class AcceptanceTests { [Xunit.Fact] public void Adjacent() => Xunit.Assert.False(Api.Rule.Touches(1, 1)); }"),
            ("specs/reservations/criteria.json", """
                {"schemaVersion":1,"specVersion":"1","criteria":[{"id":"AC-01","title":"Adjacent","given":"a","when":"b","then":"c"}]}
                """),
            ("specs/reservations/links.json", """
                {"schemaVersion":1,"specVersion":"1","suite":"samples/Reservations.Api.Tests/Reservations.Api.Tests.csproj",
                 "links":[{"criterionId":"AC-01","tests":["AcceptanceTests.Adjacent"]}]}
                """));
        _scenario.Tools = _scenario.Tools with { Dotnet = "dotnet" };
    }

    public ValueTask DisposeAsync()
    {
        _scenario?.Dispose();
        return ValueTask.CompletedTask;
    }

    // Attempts 1, 2 and 3
    [Theory]
    [InlineData("<", 0, AttemptOutcome.ReadyForReview, null, "compare checkout restore build verify shared-checks recheck")]
    [InlineData("<=", 1, AttemptOutcome.Blocked, "criterion-failed:AC-01", "compare checkout restore build verify recheck")]
    [InlineData("does not compile", 1, AttemptOutcome.Blocked, "build-failed", "compare checkout restore build recheck")]
    public async Task TheRealSdkGivesTheSameOutcomes(
        string sign, int exitCode, AttemptOutcome outcome, string? reason, string steps)
    {
        var candidate = await _scenario.AllowedCandidate($"// changed\n{Rule.Replace("SIGN", sign)}");

        var actual = await _scenario.Run(candidate);

        Assert.True(actual == exitCode, _scenario.Work.Output + _scenario.Work.Error);
        Assert.Equal(outcome, _scenario.Record.Outcome);
        Assert.Equal(reason is null, _scenario.Record.Reasons.Count == 0);
        if (reason is not null) Assert.Contains(reason, _scenario.Record.Reasons);
        Assert.Equal(steps, string.Join(' ', _scenario.Record.Steps.Select(step => step.Name)));
    }

    // Test frameworks 12 of specs/verify/test-frameworks.md
    [Theory]
    [InlineData("<", 0)]
    [InlineData("<=", 1)]
    public async Task ASuiteOfNUnitGivesTheSameOutcomes(string sign, int exitCode)
    {
        _scenario.Work.WriteInJudge("global.json", "{}");
        _scenario.Work.WriteInJudge("samples/Reservations.Api.Tests/Reservations.Api.Tests.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <PackageReference Include="NUnit" Version="5.0.0" />
                <PackageReference Include="NUnit3TestAdapter" Version="6.4.0" />
                <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.13.0" />
                <ProjectReference Include="../Reservations.Api/Reservations.Api.csproj" />
              </ItemGroup>
            </Project>
            """);
        _scenario.Work.WriteInJudge("samples/Reservations.Api.Tests/AcceptanceTests.cs", """
            public class AcceptanceTests
            {
                [NUnit.Framework.Test] public void Adjacent() => NUnit.Framework.Assert.That(Api.Rule.Touches(1, 1), NUnit.Framework.Is.False);
            }
            """);
        await _scenario.Work.CommitJudgeAsync();
        _scenario.Work.Approve();
        _scenario.Tools = _scenario.Tools with { Revision = _scenario.Work.Approved };
        await _scenario.Work.Git(_scenario.Work.Agent, "pull", "--quiet", "--ff-only");

        var actual = await _scenario.Run(await _scenario.AllowedCandidate($"// changed\n{Rule.Replace("SIGN", sign)}"));

        Assert.True(actual == exitCode, _scenario.Work.Output + _scenario.Work.Error);
        Assert.Equal(exitCode == 0 ? [] : ["criterion-failed:AC-01", "test-process-exit-code:1"], _scenario.Record.Reasons);
    }

    // Attempts 3
    [Fact]
    public async Task ARestoreThatFailsIsNotForTheAgent()
    {
        _scenario.Work.WriteInJudge(
            "nuget.config", """<configuration><packageSources><clear /><add key="none" value="./missing" /></packageSources></configuration>""");
        _scenario.Work.WriteInJudge("samples/Reservations.Api/Reservations.Api.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup><PackageReference Include="VerdictTrail.DoesNotExist" Version="1.0.0" /></ItemGroup>
            </Project>
            """);
        await _scenario.Work.CommitJudgeAsync();
        _scenario.Work.Approve();
        _scenario.Tools = _scenario.Tools with { Revision = _scenario.Work.Approved };
        await _scenario.Work.Git(_scenario.Work.Agent, "pull", "--quiet", "--ff-only");

        Assert.Equal(3, await _scenario.Run(await _scenario.AllowedCandidate()));

        Assert.Equal(["attempt-stopped:restore"], _scenario.Record.Reasons);
        Assert.Equal(["compare", "checkout", "restore"], _scenario.Record.Steps.Select(step => step.Name));
    }

    // Attempts 8: the first case of "Why" in the specification.
    [Fact]
    public async Task ACommandAboveTheAttemptsDoesNotRun()
    {
        var ran = _scenario.Work.PathOf("ran");
        await File.WriteAllTextAsync(
            Path.Combine(_scenario.Attempts, "Directory.Build.targets"),
            $"""<Project><Target Name="Above" BeforeTargets="Restore;Build"><Touch Files="{ran}" AlwaysCreate="true" /></Target></Project>""",
            TestContext.Current.CancellationToken);

        Assert.Equal(2, await _scenario.Run(await _scenario.AllowedCandidate()));

        Assert.False(File.Exists(ran));
    }
}
