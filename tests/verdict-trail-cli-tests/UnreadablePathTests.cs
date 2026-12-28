namespace VerdictTrail.Cli.Tests;

/// <summary>
/// NuGet tool 28 to 30. The bytes are written as for printf. A Mac refuses a file with such a name, but its Git can still have
/// one, as with a file that was deleted without staging it. Only Linux runs the cases with the file on disk.
/// </summary>
public sealed class UnreadablePathTests : IDisposable
{
    private const string Name = @"a\377b";
    private const string Printed = @"a\xffb";
    private const string Replaced = "a\uFFFDb";

    // More than the 256 bytes that .NET reads first, with the invalid byte at the end.
    private static readonly string LongTarget = $"{string.Concat(Enumerable.Repeat("folder/", 60))}x\\377";

    private static readonly string[] Files =
        ["--criteria", ApprovedChecksScenario.Criteria, "--links", ApprovedChecksScenario.Links];

    private ApprovedChecksScenario? _made;

    private ApprovedChecksScenario Scenario => _made!;

    public void Dispose() => _made?.Dispose();

    // NuGet tool 28
    [Theory]
    [InlineData("verify", "tracked")]
    [InlineData("check", "tracked")]
    [InlineData("weak-tests", "tracked")]
    [InlineData("verify", "new")]
    [InlineData("check", "new")]
    [InlineData("weak-tests", "new")]
    public async Task ANameThatCannotBeReadStops(string command, string kind)
    {
        Assert.SkipWhen(kind == "new" && OperatingSystem.IsMacOS(), "A Mac refuses to create a name that is not valid UTF-8.");
        await CreateAsync();
        // The one that a tolerant reading would take for it.
        Scenario.Write(Replaced, "another file");
        if (command == "check") Assert.Equal(1, await Scenario.Verify());
        ForgetCalls();
        await (kind == "new" ? Scenario.Shell($"printf new > \"$(printf '{Name}')\"") : StageAsync(Name));

        try
        {
            await AssertStopsAsync(command, Printed);
        }
        finally
        {
            // .NET cannot delete it.
            if (kind == "new") await Scenario.Shell("rm -f a*b");
        }
    }

    // NuGet tool 28
    [Fact]
    public async Task AnIgnoredNameThatCannotBeReadChangesNothing()
    {
        Assert.SkipWhen(OperatingSystem.IsMacOS(), "A Mac refuses to create a name that is not valid UTF-8.");
        await CreateAsync();
        await Scenario.Shell("mkdir -p obj; printf new > \"obj/$(printf 'a\\377b')\"");

        try
        {
            Assert.Equal(0, await Scenario.Verify());
            Assert.Equal(0, await Scenario.Check());
        }
        finally
        {
            await Scenario.Shell("rm -rf obj");
        }
    }

    // NuGet tool 28, approved checks 18
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WithAnApprovalANameThatCannotBeReadBlocks(bool approved)
    {
        await CreateAsync();
        await StageAsync(Name);
        if (approved)
        {
            await Scenario.Git("commit", "--quiet", "-m", "with the name");
            Scenario.Approve(await Scenario.Git("rev-parse", "HEAD"));
            await Scenario.Shell($"printf '{Name}\\000' | git update-index -z --force-remove --stdin");
        }

        Assert.Equal(1, await Scenario.Verify());

        Assert.Equal([$"checks-changed:{Printed}"], Scenario.Reasons);
        Assert.Equal([$"{(approved ? "deleted" : "new")} {Printed}"], Scenario.Differences);
    }

    // NuGet tool 29
    [Theory]
    [InlineData("verify", false)]
    [InlineData("check", false)]
    [InlineData("weak-tests", false)]
    [InlineData("approval", false)]
    [InlineData("verify", true)]
    [InlineData("check", true)]
    public async Task ATargetThatCannotBeReadStops(string command, bool isLong)
    {
        await CreateAsync();
        if (command == "check") Assert.Equal(0, await Scenario.Verify());
        ForgetCalls();
        await LinkAsync("link", isLong ? LongTarget : Name);

        await AssertStopsAsync(command, "'link'");
    }

    // NuGet tool 29
    [Theory]
    [InlineData("verify")]
    [InlineData("check")]
    [InlineData("weak-tests")]
    [InlineData("approval")]
    public async Task ATargetThatCannotBeReadStopsAlsoAboveATrackedFile(string command)
    {
        await CreateAsync(("folder/inner/code.cs", "code"));
        if (command == "check") Assert.Equal(0, await Scenario.Verify());
        ForgetCalls();
        Scenario.Write(".git/info/exclude", "/folder\n");
        await Scenario.Shell("rm -r folder");
        await LinkAsync("folder", Name);

        await AssertStopsAsync(command, "'folder'");
    }

    // NuGet tool 29
    [Theory]
    [InlineData("verify")]
    [InlineData("check")]
    [InlineData("weak-tests")]
    [InlineData("approval")]
    public async Task ALinkThatThePersonMayNotReadIsNotADeletedOne(string command)
    {
        await CreateAsync(("sealed/code.cs", "code"));
        if (command == "check") Assert.Equal(0, await Scenario.Verify());
        ForgetCalls();
        await Scenario.Shell("chmod 000 sealed");

        try
        {
            await AssertStopsAsync(command, "'sealed/code.cs'", "cannot be read");
            // The folder is closed, so nobody knows if it is a link.
            Assert.DoesNotContain("link", Scenario.Error);
        }
        finally
        {
            await Scenario.Shell("chmod 700 sealed");
        }
    }

    // NuGet tool 29: an ordinary file, also when an option names it.
    [Theory]
    [InlineData("verify", "code.cs")]
    [InlineData("verify", ApprovedChecksScenario.Criteria)]
    [InlineData("verify", ApprovedChecksScenario.Links)]
    [InlineData("weak-tests", "code.cs")]
    [InlineData("weak-tests", ApprovedChecksScenario.Criteria)]
    [InlineData("weak-tests", ApprovedChecksScenario.Links)]
    [InlineData("approval", "code.cs")]
    [InlineData("approval", ApprovedChecksScenario.Criteria)]
    [InlineData("approval", ApprovedChecksScenario.Links)]
    [InlineData("check", "code.cs")]
    [InlineData("check", ApprovedChecksScenario.Criteria)]
    [InlineData("check", ApprovedChecksScenario.Links)]
    [InlineData("check", "{run}/results.trx")]
    [InlineData("check", "{run}/evidence.json")]
    [InlineData("evaluate", ApprovedChecksScenario.Criteria)]
    [InlineData("evaluate", ApprovedChecksScenario.Links)]
    [InlineData("evaluate", "{run}/results.trx")]
    public async Task AFileWithoutPermissionToReadItIsNamed(string command, string path)
    {
        await CreateAsync(("code.cs", "code"));
        if (command is "check" or "evaluate") Assert.Equal(0, await Scenario.Verify());
        var run = Scenario.Runs.Length == 0 ? "" : $"artifacts/runs/{Path.GetFileName(Scenario.Runs[0])}";
        // It looks for the evidence, which it cannot do later.
        var evidence = command == "check" ? Scenario.EvidencePath : "";
        path = path.Replace("{run}", run);
        ForgetCalls();
        await Scenario.Shell($"chmod 000 '{path}'");

        try
        {
            string[] arguments = command switch
            {
                "approval" => ["verify", .. Files, "--approval", Scenario.Approval],
                "check" => ["check", "--evidence", evidence],
                "evaluate" => ["evaluate", .. Files, "--trx", $"{run}/results.trx"],
                _ => [command, .. Files],
            };
            var runs = Scenario.Runs.Length;

            Assert.Equal(3, await Scenario.RunAsync(arguments));

            Assert.Contains($"'{path}' cannot be read.", Scenario.Error);
            Assert.Equal(runs, Scenario.Runs.Length);
            Assert.False(File.Exists(Scenario.PathOf("calls")), "Something ran.");
        }
        finally
        {
            await Scenario.Shell($"chmod 600 '{path}'");
        }
    }

    // NuGet tool 29: nobody may look in the folder, so not even whether the file is a link.
    [Theory]
    [InlineData("verify", "specs/reservations", "criteria.json")]
    [InlineData("weak-tests", "specs/reservations", "criteria.json")]
    [InlineData("approval", "specs/reservations", "criteria.json")]
    [InlineData("check", "{run}", "evidence.json")]
    [InlineData("evaluate", "{run}", "results.trx")]
    public async Task AnOptionInAClosedFolderIsNamed(string command, string folder, string file)
    {
        await CreateAsync();
        if (command is "check" or "evaluate") Assert.Equal(0, await Scenario.Verify());
        if (folder == "{run}") folder = $"artifacts/runs/{Path.GetFileName(Scenario.Run)}";
        ForgetCalls();
        await Scenario.Shell($"chmod 000 '{folder}'");

        try
        {
            string[] arguments = command switch
            {
                "approval" => ["verify", .. Files, "--approval", Scenario.Approval],
                "check" => ["check", "--evidence", $"{folder}/{file}"],
                "evaluate" => ["evaluate", .. Files, "--trx", $"{folder}/{file}"],
                _ => [command, .. Files],
            };

            Assert.Equal(3, await Scenario.RunAsync(arguments));

            Assert.Contains($"'{folder}/{file}' cannot be read.", Scenario.Error);
            Assert.False(File.Exists(Scenario.PathOf("calls")), "Something ran.");
        }
        finally
        {
            await Scenario.Shell($"chmod 700 '{folder}'");
        }
    }

    // NuGet tool 29: these are read after the build, so the reading of the code did not find them closed.
    [Theory]
    [InlineData("verify", "global.json")]
    [InlineData("verify", "suite.dll")]
    [InlineData("approval", "global.json")]
    [InlineData("approval", "suite.dll")]
    public async Task AFileThatIsClosedDuringTheBuildIsNamed(string command, string file)
    {
        await CreateAsync(("global.json", "{}"));
        await File.WriteAllTextAsync(Scenario.PathOf("suite.dll"), "built", TestContext.Current.CancellationToken);
        Scenario.Builds(Scenario.PathOf("suite.dll"));
        Scenario.During("build", file == "global.json" ? "chmod 000 global.json" : $"chmod 000 '{Scenario.PathOf(file)}'");

        try
        {
            Assert.Equal(3, await Scenario.RunAsync(
                command == "approval" ? ["verify", .. Files, "--approval", Scenario.Approval] : ["verify", .. Files]));

            Assert.Contains($"'{file}' cannot be read.", Scenario.Error);
            Assert.DoesNotContain(Scenario.PathOf(""), Scenario.Error);
        }
        finally
        {
            await Scenario.Shell("chmod 600 global.json");
        }
    }

    // NuGet tool 29: in a closed folder, .NET says that the file does not exist. The suite can close it while it runs.
    [Theory]
    [InlineData("verify", "build")]
    [InlineData("verify", "test")]
    [InlineData("approval", "build")]
    [InlineData("approval", "test")]
    public async Task ACompiledSuiteInAClosedFolderIsNotAMissingOne(string command, string during)
    {
        await CreateAsync();
        var folder = Scenario.PathOf("output");
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "suite.dll"), "built", TestContext.Current.CancellationToken);
        Scenario.Builds(Path.Combine(folder, "suite.dll"));
        Scenario.During(during, $"chmod 000 '{folder}'");

        try
        {
            Assert.Equal(3, await Scenario.RunAsync(
                command == "approval" ? ["verify", .. Files, "--approval", Scenario.Approval] : ["verify", .. Files]));

            Assert.Contains("'suite.dll' cannot be read.", Scenario.Error);
        }
        finally
        {
            await Scenario.Shell($"chmod 700 '{folder}'");
        }
    }

    // NuGet tool 29
    [Fact]
    public async Task ATargetOfTheApprovedRevisionThatCannotBeReadStopsBeforeAnythingRuns()
    {
        await CreateAsync();
        await LinkAsync("link", Name);
        await Scenario.ApproveNow();
        Scenario.Delete("link");

        await AssertStopsAsync("approval", "'link'");
    }

    // NuGet tool 29
    [Fact]
    public async Task TheOtherTargetsWorkAsBefore()
    {
        await CreateAsync();
        await LinkAsync("valid", @"a\357\277\275b");
        await LinkAsync("broken", "nowhere");
        await LinkAsync("long", string.Concat(Enumerable.Repeat("folder/", 60)));
        await LinkAsync("ignored.user", Name);
        await Scenario.ApproveNow();

        Assert.Equal(0, await Scenario.Verify());
        Assert.Equal(0, await Scenario.Check());

        Assert.Equal(Replaced, new FileInfo(Scenario.Seen(1, "valid")).LinkTarget);
        Assert.Equal(Replaced, new FileInfo(Scenario.Seen(2, "valid")).LinkTarget);
    }

    // NuGet tool 29
    [Theory]
    [InlineData("verify", ApprovedChecksScenario.Suite + "Reservations.Api.Tests.csproj")]
    [InlineData("weak-tests", ApprovedChecksScenario.Suite + "Reservations.Api.Tests.csproj")]
    [InlineData("approval", ApprovedChecksScenario.Suite + "Reservations.Api.Tests.csproj")]
    [InlineData("weak-tests", "dotnet-tools.json")]
    [InlineData("check", ApprovedChecksScenario.Criteria)]
    [InlineData("check", "artifacts/runs/{run}/results.trx")]
    public async Task ATargetInAFileThatTheToolLooksForIsNotAnInvalidOption(string command, string path)
    {
        await CreateAsync();
        if (command == "check") Assert.Equal(0, await Scenario.Verify());
        if (path.Contains("{run}")) path = path.Replace("{run}", Path.GetFileName(Path.GetDirectoryName(Scenario.EvidencePath)));
        ForgetCalls();
        Scenario.Delete(path);
        await LinkAsync(path, Name);

        await AssertStopsAsync(command, $"'{path}'");
    }

    // NuGet tool 29: with an approval, the tool also looks where these folders really are.
    [Theory]
    [InlineData("samples/Reservations.Api.Tests")]
    [InlineData("samples/Reservations.Api")]
    public async Task ATargetOfAFolderOfTheApprovedChecksIsNotAnInvalidOption(string folder)
    {
        await CreateAsync();
        await Scenario.Shell($"rm -r '{folder}'");
        await LinkAsync(folder, Name);

        await AssertStopsAsync("approval", $"'{folder}'");
        Assert.DoesNotContain(Scenario.Root, Scenario.Error);
    }

    // NuGet tool 30: .NET takes out ".." before it follows the link in front of it, so that is the path to check.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TheSummaryIsCheckedWhereItIsWritten(bool readable)
    {
        await CreateAsync();
        var folder = Scenario.PathOf("base");
        await Scenario.Shell($"mkdir -p '{folder}' '{Scenario.PathOf("other/inner")}'; ln -s ../other/inner '{folder}/redirect'");
        await LinkAsync(readable ? Scenario.PathOf("other/summary") : $"{folder}/summary", Name);

        var code = await Scenario.RunAsync(["verify", .. Files, "--summary-file", $"{folder}/redirect/../summary"]);

        Assert.Equal(readable ? 0 : 2, code);
        Assert.Equal(readable ? 1 : 0, Scenario.Runs.Length);
        if (readable) Assert.NotEmpty(File.ReadAllText($"{folder}/summary"));
        else Assert.Contains("--summary-file: the path cannot be read.", Scenario.Error);
    }

    // NuGet tool 29
    [Fact]
    public async Task ABackslashInTheNameOfTheLinkIsNotASlash()
    {
        await CreateAsync();
        await LinkAsync(@"back\slash", Name);

        await AssertStopsAsync("verify", @"'back\\slash'");
    }

    // NuGet tool 30
    [Fact]
    public async Task AnApprovalBehindATargetThatCannotBeReadIsNotTheOneOfAnotherFile()
    {
        await CreateAsync();
        TestFiles.Copy(Scenario.Approval, Scenario.PathOf(Replaced));
        var link = Scenario.PathOf("approval-link.json");
        await LinkAsync(link, Name);

        Assert.Equal(2, await Scenario.Verify(link));

        Assert.Contains("--approval", Scenario.Error);
        Assert.Empty(Scenario.Runs);
    }

    private async Task CreateAsync(params (string Path, string Content)[] more) => _made = await ApprovedChecksScenario.CreateAsync(
        [
            ("dotnet-tools.json", """{"version":1,"isRoot":true,"tools":{"dotnet-stryker":{"version":"5.2.0","commands":["dotnet-stryker"]}}}"""),
            .. more,
        ]);

    private void ForgetCalls() => File.Delete(Scenario.PathOf("calls"));

    private Task LinkAsync(string path, string target) => Scenario.Shell($"ln -s \"$(printf '{target}')\" '{path}'");

    private Task StageAsync(string name) => Scenario.Shell(
        $"id=$(printf code | git hash-object -w --stdin); printf \"100644 $id\\t{name}\\000\" | git update-index -z --index-info");

    private async Task AssertStopsAsync(string command, string named, string reason = "UTF-8")
    {
        var runs = Scenario.Runs.Length;

        Assert.Equal(3, command switch
        {
            "approval" => await Scenario.Verify(),
            "check" => await Scenario.Check(),
            _ => await Scenario.RunAsync([command, .. Files]),
        });

        Assert.Contains(named, Scenario.Error);
        Assert.Contains(reason, Scenario.Error);
        Assert.Equal(runs, Scenario.Runs.Length);
        Assert.False(File.Exists(Scenario.PathOf("calls")), "Something ran.");
    }
}
