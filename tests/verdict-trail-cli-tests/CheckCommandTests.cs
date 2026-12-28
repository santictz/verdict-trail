using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace VerdictTrail.Cli.Tests;

public sealed class CheckCommandTests : IDisposable
{
    private const string EvidencePath = "artifacts/evidence.json";
    private const string TrxPath = "artifacts/results.trx";

    private readonly TemporaryRepository _repository = new();

    public void Dispose() => _repository.Dispose();

    [Fact]
    public async Task AcceptsEvidenceThatStillDescribesTheCode()
    {
        await WriteEvidenceAsync();

        await AssertCheckAsync(0);
    }

    [Fact]
    public async Task StillAcceptsItAfterCommittingTheSameContent()
    {
        await WriteEvidenceAsync();
        await _repository.CommitAllAsync();

        await AssertCheckAsync(0);
    }

    [Theory]
    [InlineData("bin/output.txt")]
    [InlineData("src/project/obj/cache.txt")]
    [InlineData("artifacts/other.txt")]
    public async Task LeavesOutWhatGitIgnores(string path)
    {
        await WriteEvidenceAsync();
        _repository.Write(path, "changed");

        await AssertCheckAsync(0);
    }

    // NuGet tool 26
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReportsStaleEvidenceWhenALinkAndAFileWithItsTargetTakeEachOthersPlace(bool linkFirst)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows asks for a permission to create links.");
        var path = Path.Combine(_repository.Root, "Rule.cs");
        Put(linkFirst);
        await WriteEvidenceAsync();
        await AssertCheckAsync(0);

        File.Delete(path);
        Put(!linkFirst);

        await AssertCheckAsync(1, "evidence-stale");

        void Put(bool link)
        {
            if (link) File.CreateSymbolicLink(path, "Other.cs");
            else File.WriteAllText(path, "Other.cs");
        }
    }

    // NuGet tool 27
    [Fact]
    public async Task ReportsStaleEvidenceWithTheHashOfAnEarlierVersion()
    {
        await WriteEvidenceAsync();
        await AssertCheckAsync(0);

        await RefreshEvidenceAsync(beforeRule9: true);

        await AssertCheckAsync(1, "evidence-stale");
    }

    // NuGet tool 17
    [Theory]
    [InlineData("bin/Rules.cs")]
    [InlineData("src/project/obj/Rules.cs")]
    [InlineData("artifacts/Rules.cs")]
    public async Task ReportsStaleEvidenceWhenAFollowedFileOfAnIgnoredFolderChanges(string path)
    {
        _repository.Write(path, "original");
        await _repository.GitAsync("add", "--force", path);
        await WriteEvidenceAsync();
        await AssertCheckAsync(0);

        _repository.Write(path, "changed");

        await AssertCheckAsync(1, "evidence-stale");
    }

    // NuGet tool 17
    [Theory]
    [InlineData(null)]
    [InlineData("original")]
    public async Task ReportsStaleEvidenceWhenANewFileThatGitShowsInANestedBinChanges(string? before)
    {
        const string path = "src/rules/bin/Rules.cs";
        _repository.Write(".git/info/exclude", "/artifacts/\n/bin/\n");
        await WriteEvidenceAsync();
        if (before is not null)
        {
            _repository.Write(path, before);
            await RefreshEvidenceAsync();
        }

        await AssertCheckAsync(0);
        _repository.Write(path, "changed");

        await AssertCheckAsync(1, "evidence-stale");
    }

    [Theory]
    [InlineData("code.txt")]
    [InlineData("untracked.txt")]
    [InlineData("src/artifacts/nested.txt")]
    [InlineData("specs/reservations/links.json")]
    public async Task ReportsStaleEvidenceWhenAFileChanges(string path)
    {
        await WriteEvidenceAsync();
        _repository.Write(path, "changed");

        await AssertCheckAsync(1, "evidence-stale");
    }

    [Fact]
    public async Task ReportsStaleEvidenceWhenAFileIsDeleted()
    {
        await WriteEvidenceAsync();
        File.Delete(Path.Combine(_repository.Root, "code.txt"));

        await AssertCheckAsync(1, "evidence-stale");
    }

    [Fact]
    public async Task ReportsATrxThatChanged()
    {
        await WriteEvidenceAsync();
        _repository.Write(TrxPath, "changed");

        await AssertCheckAsync(1, "evidence-tampered-or-corrupt");
    }

    [Fact]
    public async Task ReportsATrxThatIsGone()
    {
        await WriteEvidenceAsync();
        File.Delete(Path.Combine(_repository.Root, TrxPath));

        await AssertCheckAsync(1, "evidence-tampered-or-corrupt");
    }

    [Fact]
    public async Task ReportsADecisionThatItsInputsDoNotSupport()
    {
        await WriteEvidenceAsync(evidence => evidence["inputs"]!["testExitCode"] = 2);

        await AssertCheckAsync(1, "evidence-tampered-or-corrupt");
    }

    [Fact]
    public async Task KeepsTheReasonsOfABlockedRun()
    {
        await WriteEvidenceAsync(evidence =>
        {
            evidence["inputs"]!["testExitCode"] = 2;
            evidence["decision"] = JsonNode.Parse("""{"status":"blocked","reasons":["test-process-exit-code:2"]}""");
        });

        await AssertCheckAsync(1, "test-process-exit-code:2");
    }

    [Fact]
    public async Task NeverAcceptsImportedEvidence()
    {
        await WriteEvidenceAsync(evidence =>
        {
            evidence["source"] = "imported";
            evidence["subject"] = null;
            evidence["execution"] = null;
            evidence["decision"] = JsonNode.Parse("{\"status\":\"blocked\",\"reasons\":[\"evidence-not-bound-to-code\"]}");
        });

        await AssertCheckAsync(1, "evidence-not-bound-to-code");
    }

    // Run review 12
    [Fact]
    public async Task ReportsRewrittenResultsInImportedEvidence()
    {
        await WriteEvidenceAsync(evidence =>
        {
            evidence["source"] = "imported";
            evidence["subject"] = null;
            evidence["execution"] = null;
            evidence["decision"] = JsonNode.Parse("{\"status\":\"blocked\",\"reasons\":[\"evidence-not-bound-to-code\"]}");
            evidence["criteria"]![0]!["status"] = "failed";
        });

        await AssertCheckAsync(1, "evidence-not-bound-to-code", "evidence-tampered-or-corrupt");
    }

    // Run review 12
    [Fact]
    public async Task ReportsRewrittenResultsInStaleEvidence()
    {
        await WriteEvidenceAsync(evidence => evidence["criteria"]![0]!["status"] = "failed");
        _repository.Write("code.txt", "changed");

        await AssertCheckAsync(1, "evidence-stale", "evidence-tampered-or-corrupt");
    }

    // Without --exit-code the evidence has no exit code, which is not the same as a timeout.
    [Fact]
    public async Task DoesNotMistakeAnImportWithoutAnExitCodeForATamperedOne()
    {
        _repository.Write(TrxPath, File.ReadAllText(Path.Combine(_repository.Root, "fixtures/trx/correct.trx")));
        await _repository.CommitAllAsync();
        var (_, output, _) = await RunAsync(
            "evaluate",
            "--criteria", "specs/reservations/criteria.json",
            "--links", "specs/reservations/links.json",
            "--trx", TrxPath);
        var saved = output.Split('\n').Single(line => line.Contains("Saved to:")).Split(':', 2)[1].Trim();
        _repository.Write(EvidencePath, File.ReadAllText(Path.Combine(_repository.Root, saved)));

        await AssertCheckAsync(1, "test-exit-code-unknown", "evidence-not-bound-to-code");
    }

    // Run review 16. The check names the folder instead of calling it a submodule.
    [Fact]
    public async Task NamesANestedWorktreeThatStopsTheCheck()
    {
        await WriteEvidenceAsync();
        await _repository.GitAsync("worktree", "add", "--quiet", "inner", "-b", "inner-branch");

        var (exitCode, _, error) = await RunAsync("check", "--evidence", EvidencePath);

        Assert.Equal(3, exitCode);
        Assert.Contains("'inner/' is a Git worktree inside the repository", error);
        Assert.Contains(".gitignore", error);
        Assert.DoesNotContain("submodule", error);
    }

    [Theory]
    [InlineData("schemaVersion")]
    [InlineData("subject")]
    [InlineData("decision")]
    [InlineData("criteria")]
    public async Task RejectsEvidenceWithAMissingMember(string member)
    {
        await WriteEvidenceAsync(evidence => evidence.Remove(member));

        await AssertCheckAsync(2);
    }

    [Fact]
    public async Task RejectsUnknownMembersAndVersions()
    {
        await WriteEvidenceAsync(evidence => evidence["extra"] = 1);
        await AssertCheckAsync(2);

        await WriteEvidenceAsync(evidence => evidence["schemaVersion"] = 1);
        await AssertCheckAsync(2);
    }

    [Fact]
    public async Task RejectsGeneratedEvidenceWithoutASubject()
    {
        await WriteEvidenceAsync(evidence => evidence["subject"] = null);

        await AssertCheckAsync(2);
    }

    /// <summary>Evidence of a passing run on the current content, with an optional change on top.</summary>
    private async Task WriteEvidenceAsync(Action<JsonObject>? change = null)
    {
        _repository.Write("code.txt", "original");
        _repository.Write(TrxPath, File.ReadAllText(Path.Combine(_repository.Root, "fixtures/trx/correct.trx")));
        await _repository.CommitAllAsync();

        var (_, output, error) = await RunAsync(
            "evaluate",
            "--criteria", "specs/reservations/criteria.json",
            "--links", "specs/reservations/links.json",
            "--trx", TrxPath,
            "--exit-code", "0");
        Assert.Empty(error);
        var saved = output.Split('\n').Single(line => line.Contains("Saved to:")).Split(':', 2)[1].Trim();
        var evidence = JsonNode.Parse(File.ReadAllText(Path.Combine(_repository.Root, saved)))!.AsObject();

        evidence["source"] = "generated";
        evidence["subject"] = new JsonObject
        {
            ["commit"] = "0000000000000000000000000000000000000000",
            ["workingTreeDirty"] = false,
            ["treeSha256"] = ComputeTreeSha256(),
            ["variant"] = "production",
        };
        evidence["execution"] = new JsonObject
        {
            ["startedAtUtc"] = "2030-01-01T00:00:00+00:00",
            ["finishedAtUtc"] = "2030-01-01T00:00:01+00:00",
            ["sdkVersion"] = "10.0.404",
            // Only a text. Real evidence of this version has the earlier hash, as in ReportsStaleEvidenceWithTheHashOfAnEarlierVersion.
            ["toolVersion"] = "0.2.0.0",
            ["suitePath"] = "samples/Reservations.Api.Tests/Reservations.Api.Tests.csproj",
            ["suiteAssemblySha256"] = null,
        };
        evidence["decision"] = JsonNode.Parse("""{"status":"readyForReview","reasons":[]}""");
        change?.Invoke(evidence);
        _repository.Write(EvidencePath, evidence.ToJsonString());
    }

    /// <summary>The same evidence for the files that are there now.</summary>
    private async Task RefreshEvidenceAsync(bool beforeRule9 = false)
    {
        var evidence = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(_repository.Root, EvidencePath)))!;
        evidence["subject"]!["treeSha256"] = ComputeTreeSha256(beforeRule9);
        _repository.Write(EvidencePath, evidence.ToJsonString());
    }

    /// <summary>The rule documented in the README, written again here so the test does not trust the code it checks.</summary>
    /// <param name="beforeRule9">As the versions up to 0.3.0-preview.1 did it.</param>
    private string ComputeTreeSha256(bool beforeRule9 = false)
    {
        // These tests leave only one kind of source file in the ignored folders, and Git shows it.
        var lines = Directory.EnumerateFiles(_repository.Root, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(_repository.Root, file).Replace('\\', '/'))
            .Where(path => !path.StartsWith(".git/", StringComparison.Ordinal)
                && (!path.StartsWith("artifacts/", StringComparison.Ordinal) || path.EndsWith("Rules.cs", StringComparison.Ordinal)))
            .Order(StringComparer.Ordinal)
            .Select(path => $"{path}\0{ValueOf(new FileInfo(Path.Combine(_repository.Root, path)))}\n");
        return Hash(Encoding.UTF8.GetBytes((beforeRule9 ? "" : "verdict-trail-tree\u00002\n") + string.Concat(lines)));

        string ValueOf(FileInfo file) => file.LinkTarget is { } target
            ? (beforeRule9 ? "" : "link ") + Hash(Encoding.UTF8.GetBytes(target))
            : Hash(File.ReadAllBytes(file.FullName));
    }

    private static string Hash(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));

    private async Task AssertCheckAsync(int exitCode, params string[] reasons)
    {
        var (actual, output, error) = await RunAsync("check", "--evidence", EvidencePath);

        Assert.True(exitCode == actual, $"Exit code {actual}. {output}{error}");
        Assert.Equal(reasons, output.Split('\n').Where(line => line.StartsWith("    - ")).Select(line => line[6..].Trim()));
    }

    private async Task<(int ExitCode, string Output, string Error)> RunAsync(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = await Application.RunAsync(args, _repository.Root, output, error);
        return (exitCode, output.ToString(), error.ToString());
    }
}
