using System.IO.Compression;
using System.Reflection.Metadata;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace VerdictTrail.Cli.Tests;

/// <summary>The checks of specs/verify/nuget-tool.md that need the real package. The suite comes from nuget.org.</summary>
public sealed class PackageTests(InstalledTool tool) : IClassFixture<InstalledTool>, IDisposable
{
    private const string Report = "reports/results.trx";
    private static readonly string[] Files = ["--criteria", "specs/criteria.json", "--links", "specs/links.json"];

    private readonly TemporaryRepository _repository = new();
    private string _output = "", _error = "";

    public void Dispose() => _repository.Dispose();

    // NuGet tool 1, 2, 3 and 6
    [Fact]
    public async Task VerifiesAnotherRepositoryFromItsFirstRun()
    {
        await CreateRepositoryAsync();
        var approval = tool.PathOf($"{Guid.NewGuid():N}.json");
        await ApproveAsync(approval);
        string[][] commands =
        [
            ["verify", .. Files], ["verify", .. Files, "--approval", approval], ["evaluate", .. Files, "--trx", Report],
        ];
        foreach (var command in commands)
        {
            await AssertExit(3, command);
            Assert.All(["/artifacts/", "bin/", "obj/"], line => Assert.Contains(line, _error));
        }

        Assert.Empty(Directory.GetDirectories(_repository.Root, "artifacts"));
        Assert.Empty(Directory.GetDirectories(_repository.Root, "obj", SearchOption.AllDirectories));

        _repository.Write(".gitignore", "/artifacts/\n");
        await _repository.CommitAllAsync();
        await AssertExit(3, commands[0]);
        Assert.Matches("'tests/(bin|obj)/", _error);

        _repository.Write(".gitignore", InTheReadme("text", 0));
        await _repository.CommitAllAsync();
        await ApproveAsync(approval);
        await AssertExit(0, commands[0]);
        await AssertExit(0, commands[0]);
        await AssertVersionAsync();
        var evidence = SavedEvidence();
        await AssertExit(0, commands[1]);
        await AssertVersionAsync();
        await AssertExit(0, "check", "--evidence", evidence);

        _repository.Write("tests/Rule.cs", Rule("<"));
        await AssertExit(1, "check", "--evidence", evidence);
        Assert.Contains("evidence-stale", _output);
        await AssertExit(1, commands[0]);
        Assert.Contains("criterion-failed:AC-01", _output);
    }

    // NuGet tool 5
    [Fact]
    public async Task HelpAndTheVersionWorkOutsideARepository()
    {
        var folder = tool.Outside;
        Assert.Equal((0, ""), await RunIn("--help"));
        Assert.Contains("verdict-trail verify", _output);
        Assert.Equal((0, ""), await RunIn("--version"));
        Assert.Equal(PackageVersion(), _output.Trim());
        Assert.Equal(2, (await RunIn()).ExitCode);
        Assert.Equal(2, (await RunIn("unknown")).ExitCode);
        Assert.Equal(2, (await RunIn("--version", "extra")).ExitCode);

        async Task<(int? ExitCode, string Error)> RunIn(params string[] arguments)
        {
            (var exitCode, _output, _error) = await tool.RunAsync(folder, arguments);
            return (exitCode, _error);
        }
    }

    // NuGet tool 4
    [Fact]
    public void HasOnlyItsFiles()
    {
        using var package = ZipFile.OpenRead(tool.Package);
        string[] names = [.. package.Entries.Select(entry => entry.FullName)
            .Where(name => !name.StartsWith("package/", StringComparison.Ordinal) && !name.StartsWith("_rels/", StringComparison.Ordinal))];

        const string folder = "tools/net10.0/any/";
        Assert.Equal(
            [
                "LICENSE", "README.md", "[Content_Types].xml", $"{folder}DotnetToolSettings.xml",
                $"{folder}verdict-trail-core.dll", $"{folder}verdict-trail-core.pdb",
                $"{folder}verdict-trail-workspace.dll", $"{folder}verdict-trail-workspace.pdb",
                $"{folder}verdict-trail.deps.json", $"{folder}verdict-trail.dll", $"{folder}verdict-trail.pdb",
                $"{folder}verdict-trail.runtimeconfig.json", "verdict-trail.nuspec",
            ],
            names.Order(StringComparer.Ordinal));
        Assert.Equal(File.ReadAllText(Path.Combine(InstalledTool.Sources, "LICENSE")), Text(package, "LICENSE"));
    }

    // NuGet tool 4
    [Fact]
    public void SaysWhatItIs()
    {
        using var package = ZipFile.OpenRead(tool.Package);
        var metadata = XDocument.Load(new MemoryStream(Bytes(package.GetEntry("verdict-trail.nuspec")!))).Root!.Elements().Single();

        Assert.Equal("verdict-trail", Value("id"));
        Assert.Equal("Apache-2.0", Value("license"));
        Assert.Equal("README.md", Value("readme"));
        Assert.DoesNotContain("Package Description", Value("description"));
        Assert.Equal("https://github.com/santictz/verdict-trail", Element("repository").Attribute("url")!.Value);
        Assert.Matches("^[0-9a-f]{40}$", Element("repository").Attribute("commit")!.Value);

        string Value(string name) => Element(name).Value;
        XElement Element(string name) => Assert.Single(metadata.Elements(), element => element.Name.LocalName == name);
    }

    // NuGet tool 4
    [Fact]
    public void HasNoPathOfTheComputerThatBuiltIt()
    {
        using var package = ZipFile.OpenRead(tool.Package);
        string[] places = [InstalledTool.Sources, Path.GetDirectoryName(tool.PathOf("x"))!, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)];
        foreach (var entry in package.Entries)
        {
            var bytes = Bytes(entry);
            foreach (var place in places)
            {
                Assert.True(
                    bytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes(place)) < 0 && bytes.AsSpan().IndexOf(Encoding.Unicode.GetBytes(place)) < 0,
                    $"{entry.FullName} has '{place}'.");
            }
        }
    }

    // NuGet tool 4: a PDB saves the path of each source in pieces, so the search above does not find it.
    [Fact]
    public void ItsSourcesHaveNoPathOfTheComputerThatBuiltIt()
    {
        using var package = ZipFile.OpenRead(tool.Package);
        foreach (var entry in package.Entries.Where(entry => entry.Name.EndsWith(".pdb", StringComparison.Ordinal)))
        {
            using var symbols = MetadataReaderProvider.FromPortablePdbStream(new MemoryStream(Bytes(entry)));
            var reader = symbols.GetMetadataReader();
            string[] sources = [.. reader.Documents.Select(handle => reader.GetString(reader.GetDocument(handle).Name))];

            Assert.NotEmpty(sources);
            Assert.All(sources, source => Assert.StartsWith("/_/", source));
        }
    }

    // NuGet tool 4: nuget.org does not follow a relative link.
    [Fact]
    public void ItsReadmeHasOnlyCompleteLinks()
    {
        using var package = ZipFile.OpenRead(tool.Package);
        var links = Regex.Matches(Text(package, "README.md"), @"\]\(([^)]*)\)").Select(match => match.Groups[1].Value).ToArray();

        Assert.NotEmpty(links);
        Assert.All(links, link => Assert.StartsWith("https://", link));
    }

    // NuGet tool 16
    [Fact]
    public void ALaterMajorVersionOfDotnetIsAllowed()
    {
        using var package = ZipFile.OpenRead(tool.Package);
        var options = JsonNode.Parse(Text(package, "tools/net10.0/any/verdict-trail.runtimeconfig.json"))!["runtimeOptions"]!;

        Assert.Equal("Major", (string?)options["rollForward"]);
        Assert.Equal("Microsoft.NETCore.App", (string?)options["framework"]!["name"]);
    }

    [Fact]
    public void WhatIsInstalledIsWhatWasBuilt()
    {
        using var package = ZipFile.OpenRead(tool.Package);
        var installed = tool.PathOf($"cache/verdict-trail/{PackageVersion()}");

        Assert.All(package.Entries.Where(entry => entry.FullName.StartsWith("tools/", StringComparison.Ordinal)), entry =>
            Assert.Equal(Bytes(entry), File.ReadAllBytes(Path.Combine(installed, entry.FullName))));
    }

    private async Task CreateRepositoryAsync()
    {
        // Only the files of a person who starts: no fixture and no specification of this repository.
        foreach (var folder in new[] { "specs", "fixtures" }) Directory.Delete(Path.Combine(_repository.Root, folder), recursive: true);
        File.Delete(Path.Combine(_repository.Root, ".git/info/exclude"));
        tool.AddManifestTo(_repository.Root);
        _repository.Write("specs/criteria.json", InTheReadme("json", 0));
        _repository.Write("specs/links.json", InTheReadme("json", 1));
        _repository.Write("tests/Tests.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
              <ItemGroup>
                <PackageReference Include="NUnit" Version="5.0.0" />
                <PackageReference Include="NUnit3TestAdapter" Version="6.4.0" />
                <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.13.0" />
              </ItemGroup>
            </Project>
            """);
        _repository.Write("tests/Rule.cs", Rule("<="));
        _repository.Write("tests/RuleTests.cs", """
            namespace Tickets;
            public class RuleTests
            {
                [NUnit.Framework.Test]
                public void EighteenIsAnAdult() => NUnit.Framework.Assert.That(Rule.IsAdult(18));
            }
            """);
        _repository.Write(Report, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures/trx/correct.trx")));
        await _repository.CommitAllAsync();
    }

    /// <summary>The examples of the readme are the ones that run here, so they work as written.</summary>
    private string InTheReadme(string language, int index)
    {
        using var package = ZipFile.OpenRead(tool.Package);
        return Regex.Matches(Text(package, "README.md").ReplaceLineEndings("\n"), $"```{language}\n(.*?)```", RegexOptions.Singleline)[index].Groups[1].Value;
    }

    private static string Rule(string comparison) =>
        $"namespace Tickets; public static class Rule {{ public static bool IsAdult(int age) => 18 {comparison} age; }}";

    private async Task ApproveAsync(string approval)
    {
        var head = await Workspace.ChildProcess.RunAsync("git", ["rev-parse", "HEAD"], _repository.Root, TimeSpan.FromSeconds(30));
        await File.WriteAllTextAsync(approval, $$"""
            {"schemaVersion":1,"approvedRevision":"{{Encoding.UTF8.GetString(head.Output).Trim()}}","allowedPaths":["src/"]}
            """);
    }

    private async Task AssertExit(int expected, params string[] arguments)
    {
        (var exitCode, _output, _error) = await tool.RunAsync(_repository.Root, arguments);
        Assert.True(expected == exitCode, $"{arguments[0]}: {exitCode}, not {expected}. {_output}{_error}");
    }

    private async Task AssertVersionAsync()
    {
        var evidence = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(_repository.Root, SavedEvidence())))!;
        Assert.Equal(PackageVersion(), (string?)evidence["execution"]!["toolVersion"]);
    }

    private string SavedEvidence() => _output.Split('\n').Single(line => line.Contains("Saved to:")).Split(':', 2)[1].Trim();

    private string PackageVersion() => Path.GetFileNameWithoutExtension(tool.Package)["verdict-trail.".Length..];

    private static string Text(ZipArchive package, string name) => Encoding.UTF8.GetString(Bytes(package.GetEntry(name)!));

    private static byte[] Bytes(ZipArchiveEntry entry)
    {
        using var content = new MemoryStream();
        using var stream = entry.Open();
        stream.CopyTo(content);
        return content.ToArray();
    }
}
