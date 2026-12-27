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

    // Weak tests 12, 16. Opt in because the tool is a network dependency.
    [Fact]
    public async Task MeasuresLinkedMethods()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("VERDICT_TRAIL_TEST_STRYKER") == "1", "Needs Stryker.NET.");
        _scenario.Write("dotnet-tools.json", """
            {"version":1,"isRoot":true,"tools":{"dotnet-stryker":{"version":"5.2.0","commands":["dotnet-stryker"]}}}
            """);
        _scenario.Write(Api + "Reservations.Api.csproj", """
            <Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>
            """);
        _scenario.Write(Rule, """
            public static class Rule
            {
                public static readonly int Limit = 2 + 3;
                public static bool Accept(int value) => value > Limit;
            }
            """);
        _scenario.Delete(Api + "Old.cs");
        _scenario.Replace(Project, "</ItemGroup>", """
            <ProjectReference Include="../Reservations.Api/Reservations.Api.csproj" /></ItemGroup>
            """);
        _scenario.Replace(AcceptanceTests, "=> throw new InvalidOperationException(\"boom\");",
            "{ if (!Rule.Accept(6)) throw new Exception(); }");
        _scenario.Replace(AcceptanceTests, "public void Same() { }",
            "public void Same() { _ = Rule.Accept(6); }");
        if (source == "nunit" && isTestingPlatform)
        {
            _scenario.Replace(AcceptanceTests, "public abstract class Base { [Test] public void Inherited() { } }",
                "public class Base { [Test] public void Inherited() { var value = Rule.Accept(6); if (this is Child && !value) throw new Exception(); } }");
        }
        string[] options = ["--criteria", Criteria, "--links", Links];
        Assert.Equal(1, await _scenario.RunAsync(["verify", .. options]));
        var evidence = File.ReadAllBytes(_scenario.InRepository(_scenario.EvidencePath));
        using var trx = File.OpenRead(Path.Combine(_scenario.Run, "results.trx"));
        var results = Core.TrxReader.Read(trx);
        var names = results.Where(t => t.Outcome == Core.TestOutcome.Passed && t.Method != null
            && !t.Method.Contains("Chosen") && !(isTestingPlatform && source == "nunit" && t.Method.Contains("Outer"))
            && !(source == "tunit" && t.Method.Contains("Instances"))).GroupBy(t => t.Method!).ToArray();
        Assert.Contains(names, n => n.Key.Contains("Generic") && n.Count() == 1);
        Assert.Contains(names, n => n.Any(t => t.TestId.Contains("My name")));
        if (source == "nunit" && !isTestingPlatform) Assert.Contains(names, n => n.Key.Contains("Instances"));
        Assert.Contains(names, n => n.Key.Contains("Inherited"));
        var json = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);
        _scenario.Write(Criteria, System.Text.Json.JsonSerializer.Serialize(new { schemaVersion = 1, specVersion = "1",
            criteria = names.Select(n => new { id = n.Key, title = "t", given = "g", when = "w", then = "t" }) }, json));
        _scenario.Write(Links, System.Text.Json.JsonSerializer.Serialize(new { schemaVersion = 1, specVersion = "1", suite = Project,
            links = names.Select(n => new { criterionId = n.Key, tests = n.Select(t => t.TestId).Distinct() }) }, json));
        var exit = await _scenario.RunAsync(["weak-tests", .. options]);
        var folder = Assert.Single(Directory.GetDirectories(_scenario.InRepository("artifacts/weak-tests")));
        Assert.True(exit == 1, $"{exit}: {_scenario.Error} {_scenario.Output} {string.Join(" ", names.Select(n => n.Key))}");
        var report = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "weak-tests.json")))!;
        var statuses = report["criteria"]!.AsArray().ToDictionary(c => (string)c!["criterion"]!, c => (string)c!["result"]!);
        Assert.Equal("WEAK", statuses["N.First.Same"]);
        Assert.Equal("ok", statuses["N.Second.Same"]);
        Assert.Contains(report["faults"]!.AsArray(), f => (string?)f!["place"] == "Not measured");
        Assert.Contains(report["faults"]!.AsArray(), f => (string?)f!["place"] == "Unnoticed" &&
            (string?)f!["replacement"] == "value >= Limit");
        if (source == "nunit" && isTestingPlatform)
        {
            Assert.Equal("WEAK", statuses["N.Base.Inherited"]);
            Assert.Equal("ok", statuses["N.Child.Inherited"]);
        }
        var log = File.ReadAllText(Path.Combine(folder, "stryker.log"));
        Assert.Equal(isTestingPlatform ? 2 : 1, log.Split("Analysis starting.").Length - 1);
        Assert.Equal(evidence, File.ReadAllBytes(_scenario.InRepository(_scenario.EvidencePath)));
        if (source == "tunit" || (source == "nunit" && isTestingPlatform))
        {
            var unsupported = source == "tunit" ? "Instances" : "Outer";
            var test = results.First(t => t.Method?.Contains(unsupported) == true);
            var links = JsonNode.Parse(File.ReadAllText(_scenario.InRepository(Links)))!;
            links["links"]![0]!["tests"] = new JsonArray(test.TestId);
            _scenario.Write(Links, links.ToJsonString());
            Assert.Equal(3, await _scenario.RunAsync(["weak-tests", .. options]));
            Assert.Contains(unsupported, _scenario.Error);
        }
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
