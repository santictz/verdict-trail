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
        var json = System.Text.Json.JsonSerializer.Serialize(new { Items = new { ProjectReference = items } });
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
}
