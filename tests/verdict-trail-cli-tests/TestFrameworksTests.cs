using System.Text.Json.Nodes;
using static VerdictTrail.Cli.Tests.ApprovedChecksScenario;

namespace VerdictTrail.Cli.Tests;

/// <summary>
/// Test frameworks 1 and 2 of specs/verify/test-frameworks.md: the same small suite in each framework, with the real SDK. Each
/// one is a class, so that they run at the same time.
/// </summary>
public abstract class TestFrameworksTests(string source, bool isTestingPlatform, string properties, params string[] packages) : IAsyncLifetime
{
    private const string Project = Suite + "Reservations.Api.Tests.csproj";
    private const string XunitCases = """["N.First.Cases(text: \"a b\", number: 1)", "N.First.Cases(text: null, number: 2)"]""";
    private const string NUnitCases = """["N.First.Cases(\"a b\",1)", "N.First.Cases(null,2)"]""";
    private const string MSTestCases = """["N.First.Cases (\"a b\",1)", "N.First.Cases (null,2)"]""";
    private const string TUnitCases = """["N.First.Cases(a b, 1)", "N.First.Cases(null, 2)"]""";

    private ApprovedChecksScenario _scenario = null!;

    public async ValueTask InitializeAsync()
    {
        var cases = JsonNode.Parse(source switch
        {
            "nunit" => NUnitCases,
            "mstest" => MSTestCases,
            "tunit" => TUnitCases,
            _ => XunitCases,
        })!.AsArray().Select(name => name!.ToJsonString()).ToArray();
        string[] tests =
        [
            "\"N.First.Same\"", "\"N.Second.Same\"", "\"N.Outer+Inner.Same\"", "\"N.First.Skipped\"",
            "\"N.Child.Inherited\"", "\"N.OtherChild.Inherited\"",
            $$"""{"name":"N.First.Cases","cases":[{{string.Join(',', cases)}}]}""",
            $$"""{"name":"N.First.Cases","cases":[{{cases[0]}}]}""",
        ];
        _scenario = await CreateAsync(
            ("global.json", isTestingPlatform ? """{ "test": { "runner": "Microsoft.Testing.Platform" } }""" : "{}"),
            (Project, $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup><TargetFramework>net10.0</TargetFramework><Nullable>enable</Nullable>{properties}</PropertyGroup>
                  <ItemGroup>{string.Concat(packages.Select(ToReference))}</ItemGroup>
                </Project>
                """),
            (AcceptanceTests, await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, $"fixtures/frameworks/{source}.cs"))),
            (Suite + "RuleTests.cs", ""),
            (Suite + "StoreTests.cs", ""),
            (Criteria, $$"""
                {"schemaVersion":1,"specVersion":"1","criteria":[{{string.Join(',', tests.Select((_, index) =>
                    $$"""{"id":"AC-0{{index + 1}}","title":"t","given":"g","when":"w","then":"t"}"""))}}]}
                """),
            (Links, $$"""
                {"schemaVersion":1,"specVersion":"1","suite":"{{Project}}","links":[{{string.Join(',', tests.Select((test, index) =>
                    $$"""{"criterionId":"AC-0{{index + 1}}","tests":[{{test}}]}"""))}}]}
                """));
        _scenario.Tools = AttemptTools.Installed;
    }

    public ValueTask DisposeAsync()
    {
        _scenario?.Dispose();
        return ValueTask.CompletedTask;
    }

    // Test frameworks 1 and 2
    [Fact]
    public async Task ItsTestsAreFoundByOneName()
    {
        var exitCode = await _scenario.RunAsync("verify", "--criteria", Criteria, "--links", Links);

        Assert.True(exitCode == 1, $"{exitCode}: {_scenario.Output}{_scenario.Error}");
        Assert.Equal(
            ["passed", "failed", "passed", "unverified", "passed", "passed", "passed", "unverified"],
            _scenario.Evidence["criteria"]!.AsArray().Select(criterion => (string?)criterion!["status"]));
        // "missing" would also be unverified.
        Assert.Equal("notExecuted", (string?)_scenario.Evidence["criteria"]![3]!["tests"]![0]!["outcome"]);
        var reasons = _scenario.Reasons;
        Assert.Equal(
            ["criterion-ambiguous:AC-08", "criterion-failed:AC-02", "criterion-unverified:AC-04", "criterion-unverified:AC-08",
                $"test-process-exit-code:{(isTestingPlatform ? 2 : 1)}"],
            reasons.Order(StringComparer.Ordinal));
        Assert.NotNull((string?)_scenario.Evidence["execution"]!["suiteAssemblySha256"]);

        // The same reasons and no other: the evidence follows from its files.
        Assert.Equal(1, await _scenario.Check());
        Assert.Equal(reasons, _scenario.Reasons);
    }

    private static string ToReference(string package) => package.Split(' ') is [var name, var version]
        ? $"""<PackageReference Include="{name}" Version="{version}" />"""
        : throw new ArgumentException(package);
}

public sealed class XunitV3Tests() : TestFrameworksTests("xunit", true, "<OutputType>Exe</OutputType>", "xunit.v3 4.0.4");

public sealed class XunitV2Tests() : TestFrameworksTests(
    "xunit", false, "", "xunit 2.9.3", "xunit.runner.visualstudio 4.0.2", "Microsoft.NET.Test.Sdk 18.13.0");

public sealed class NUnitTests() : TestFrameworksTests(
    "nunit", true, "<OutputType>Exe</OutputType><EnableNUnitRunner>true</EnableNUnitRunner>",
    "NUnit 5.0.0", "NUnit3TestAdapter 6.4.0", "Microsoft.Testing.Extensions.TrxReport 2.5.3");

public sealed class NUnitOnVsTestTests() : TestFrameworksTests(
    "nunit", false, "", "NUnit 5.0.0", "NUnit3TestAdapter 6.4.0", "Microsoft.NET.Test.Sdk 18.13.0");

public sealed class MSTestTests() : TestFrameworksTests(
    "mstest", true, "<OutputType>Exe</OutputType><EnableMSTestRunner>true</EnableMSTestRunner>", "MSTest 4.5.3");

public sealed class MSTestOnVsTestTests() : TestFrameworksTests(
    "mstest", false, "", "MSTest.TestFramework 4.5.3", "MSTest.TestAdapter 4.5.3", "Microsoft.NET.Test.Sdk 18.13.0");

public sealed class TUnitTests() : TestFrameworksTests("tunit", true, "<OutputType>Exe</OutputType>", "TUnit 1.95.10");
