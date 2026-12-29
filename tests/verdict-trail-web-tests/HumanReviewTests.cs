using System.Reflection;
using System.Security.Cryptography;
using Dapper;
using Microsoft.Data.Sqlite;
using VerdictTrail.Core;
using VerdictTrail.Web.Decisions;
using VerdictTrail.Web.Runs;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Tests;

// Decisions 1–11 and 14, against saved evidence and a real database file.
public sealed class HumanReviewTests : EvidenceFolder
{
    private const string Links = "specs/reservations/links.json";
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 30, 15, TimeSpan.Zero);

    private readonly RunReader reader;
    private readonly HumanReview review;
    private readonly Evidence evidence;
    private readonly string ready;

    public HumanReviewTests()
    {
        CommitNothing();
        var repository = new Repository(root);
        reader = new RunReader(repository);
        review = new HumanReview(reader, new DecisionStore(repository, new FixedClock()));
        evidence = Make(Copy("specs/reservations/criteria.json"), Copy(Links),
            Write(Report, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures/trx/correct.trx"))));
        ready = Save("evidence", evidence);
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private string Database => Path.Combine(root, "artifacts/decisions.db");

    private string Save(string name, Evidence value) => Write($"{Folder}/{name}.json", value.ToJson()).Sha256;

    private async Task<ViewState<DecisionHistory>> LoadAsync(string key) =>
        review.Load((await reader.LoadAsync()).Runs.Single(run => run.Summary.Key == key).Summary);

    private async Task<DecisionHistory> HistoryAsync(string key) =>
        Assert.IsType<ViewState<DecisionHistory>.Ready>(await LoadAsync(key)).Value;

    private Task<SubmitState> ApproveAsync(string key, string reason = "Checked the boundary.") =>
        review.SubmitAsync(key, new(HumanOutcome.Approved, reason));

    private Task<SubmitState> RejectAsync(string key, string reason = "Not enough.") =>
        review.SubmitAsync(key, new(HumanOutcome.Rejected, reason));

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection($"Data Source={Database};Pooling=False");
        connection.Open();
        return connection;
    }

    private long Rows()
    {
        using var connection = Open();
        return connection.ExecuteScalar<long>("SELECT count(*) FROM decisions");
    }

    private string[] Hashes() => [.. Directory.GetFiles(Path.Combine(root, "artifacts/runs"), "*", SearchOption.AllDirectories)
        .Order().Select(file => file + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))))];

    // NuGet tool 31
    [Fact]
    public async Task ATargetThatCannotBeReadSavesNoDecisionAndNamesTheLink()
    {
        LinkToInvalidBytes("link");

        var error = await Assert.ThrowsAsync<ToolException>(reader.LoadAsync);
        var failed = Assert.IsType<SubmitState.Failed>(await ApproveAsync(ready));

        Assert.Equal("link", error.Subject);
        Assert.Contains("UTF-8", failed.Message);
        Assert.Contains("link", failed.Message);
        Assert.False(File.Exists(Database));
    }

    // NuGet tool 31
    [Fact]
    public async Task ATargetThatCannotBeReadInOneRunLeavesTheOthers()
    {
        LinkToInvalidBytes("artifacts/runs/bad");
        Directory.CreateDirectory(Path.Combine(root, "artifacts/runs/worse"));
        LinkToInvalidBytes("artifacts/runs/worse/evidence.json");

        var snapshot = await reader.LoadAsync();

        Assert.Equal(ready, Assert.Single(snapshot.Runs).Summary.Key);
        // .NET does not list a broken link as a folder.
        Assert.Contains("artifacts/runs/worse/evidence.json", snapshot.Unreadable.Select(run => run.Path));
    }

    // NuGet tool 31: the link is an input of the run, so its path is only in the message.
    [Fact]
    public async Task ALongPathInOneRunIsShownWhole()
    {
        var report = $"artifacts/{string.Join('/', Enumerable.Repeat(new string('a', 200), 3))}/link";
        Directory.CreateDirectory(Path.Combine(root, Path.GetDirectoryName(report)!));
        LinkToInvalidBytes(report);
        Save("evidence-other", evidence with { RunId = "other", Inputs = evidence.Inputs with { TrxPath = report } });

        var snapshot = await reader.LoadAsync();

        Assert.Equal(ready, Assert.Single(snapshot.Runs).Summary.Key);
        Assert.Contains($"'{report}'", Assert.Single(snapshot.Unreadable).Problem);
    }

    // NuGet tool 31: a part of the path can be equal to the path of the repository.
    [Fact]
    public async Task APathWithThatOfTheRepositoryInsideIsNotChanged()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "A path of Windows cannot have another one inside.");
        var report = $"artifacts{new Repository(root).Root}/link";
        Directory.CreateDirectory(Path.Combine(root, Path.GetDirectoryName(report)!));
        LinkToInvalidBytes(report);
        Save("evidence-other", evidence with { RunId = "other", Inputs = evidence.Inputs with { TrxPath = report } });

        Assert.Contains($"'{report}'", Assert.Single((await reader.LoadAsync()).Unreadable).Problem);
    }

    // NuGet tool 31
    [Fact]
    public async Task AFolderOfRunsBehindSuchALinkIsNamed()
    {
        Directory.Move(Path.Combine(root, "artifacts/runs"), Path.Combine(root, "artifacts/moved"));
        LinkToInvalidBytes("artifacts/runs");

        var error = await Assert.ThrowsAsync<ToolException>(reader.LoadAsync);

        Assert.Equal("artifacts/runs", error.Subject);
    }

    // NuGet tool 29 and 31, run review 18. Without this, a file that nobody may look at counts as deleted.
    [Theory]
    [InlineData("sealed/code.cs")]
    [InlineData("sealed/inner/code.cs")]
    public async Task AFileInAClosedFolderAsksForPermissions(string path)
    {
        Write(path, "code");
        Git("add", "sealed");
        Close("sealed");
        try
        {
            var error = await Assert.ThrowsAnyAsync<Exception>(reader.LoadAsync);

            Assert.Contains("Check access permissions", LoadFailure.Describe(error));
        }
        finally
        {
            Open("sealed");
        }
    }

    private void Close(string folder)
    {
        // Everyone, by its number, because the name changes with the language.
        if (OperatingSystem.IsWindows()) Run("icacls", folder, "/deny", "*S-1-1-0:(OI)(CI)(RX)");
        else Run("chmod", "000", folder);
    }

    private void Open(string folder)
    {
        if (OperatingSystem.IsWindows()) Run("icacls", folder, "/remove:d", "*S-1-1-0", "/T");
        else Run("chmod", "700", folder);
    }

    private void LinkToInvalidBytes(string path) => Shell($"ln -s \"$(printf 'a\\377b')\" '{path}'");

    private void Shell(string script)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Names, links and permissions are not the same on Windows.");
        Run("sh", "-c", script);
    }

    private void Run(string program, params string[] arguments)
    {
        using var process = System.Diagnostics.Process.Start(
            new System.Diagnostics.ProcessStartInfo(program, arguments) { WorkingDirectory = root })!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }

    // Decisions 1
    [Fact]
    public async Task ViewingCreatesNoFile()
    {
        var history = await HistoryAsync(ready);

        Assert.Empty(history.Decisions);
        Assert.True(history.CanApprove);
        Assert.Empty(history.ApprovalBlockedBy);
        Assert.False(File.Exists(Database));
    }

    // Decisions 2
    [Fact]
    public async Task AnApprovalAddsOneRowAndChangesNothingElse()
    {
        var before = Hashes();

        var saved = Assert.IsType<SubmitState.Saved>(await ApproveAsync(ready, "  Checked the boundary.\n")).Decision;

        var shown = Assert.Single((await HistoryAsync(ready)).Decisions);
        Assert.Equal((1, Now, HumanOutcome.Approved, "Checked the boundary.", DecisionStanding.Applies),
            (shown.Id, shown.DecidedAtUtc, shown.Outcome, shown.Reason, shown.Standing));
        Assert.Equal((shown.Id, shown.DecidedAtUtc, shown.Outcome, shown.Reason, shown.Standing),
            (saved.Id, saved.DecidedAtUtc, saved.Outcome, saved.Reason, saved.Standing));
        Assert.Equal(1, Rows());
        Assert.Equal(before, Hashes());
        // Still ready: the new file is outside the tree hash.
        Assert.True((await HistoryAsync(ready)).CanApprove);
        Assert.Equal(["decisions.db"], Directory.GetFiles(Path.Combine(root, "artifacts")).Select(Path.GetFileName));
    }

    // Decisions 3
    [Theory]
    [InlineData(HumanOutcome.Approved, 0)]
    [InlineData(HumanOutcome.Rejected, 0)]
    [InlineData(HumanOutcome.Approved, 1001)]
    [InlineData(HumanOutcome.Rejected, 1001)]
    public async Task AReasonIsRequiredAndLimited(HumanOutcome outcome, int length)
    {
        foreach (var reason in length == 0 ? ["", " \n\t "] : new[] { new string('x', length) })
        {
            var refused = Assert.IsType<SubmitState.ReasonRejected>(await review.SubmitAsync(ready, new(outcome, reason)));
            // The screen is in English whatever the computer's own number format is.
            Assert.Equal(length == 0 ? "Write a reason." : "Use at most 1,000 characters. This reason has 1,001.", refused.Message);
        }

        Assert.False(File.Exists(Database));
        Assert.IsType<SubmitState.Saved>(await review.SubmitAsync(ready, new(outcome, " " + new string('x', 1000) + " ")));
    }

    // Decisions 4
    [Fact]
    public async Task BlockedEvidenceCanBeRejectedButNeverApproved()
    {
        var imported = Save("evidence-imported", evidence with { Source = EvidenceSource.Imported, Subject = null, Execution = null });
        var missingLink = Save("evidence-link", Make(new Repository(root).Read(evidence.Inputs.CriteriaPath),
            Copy("fixtures/demo/links-missing-ac01.json"), new Repository(root).Read(Report)));
        var tampered = Save("evidence-tampered", evidence with { Criteria = [.. evidence.Criteria.Skip(1)] });

        foreach (var (key, reason) in new[]
            { (imported, Reasons.NotBoundToCode), (missingLink, "criterion-unverified:AC-01"), (tampered, Reasons.TamperedOrCorrupt) })
        {
            var history = await HistoryAsync(key);
            Assert.False(history.CanApprove);
            Assert.Contains(reason, history.ApprovalBlockedBy);
            Assert.Contains(reason, Assert.IsType<SubmitState.NoLongerReady>(await ApproveAsync(key)).Reasons);
            Assert.False(File.Exists(Database) && Rows() > 0 && (await HistoryAsync(key)).Decisions.Count > 0);
            Assert.IsType<SubmitState.Saved>(await RejectAsync(key));
            Assert.Equal(DecisionStanding.Applies, Assert.Single((await HistoryAsync(key)).Decisions).Standing);
        }

        Assert.Equal(3, Rows());
    }

    // Decisions 4 and approved checks 19
    [Theory]
    [InlineData(false, "approved-checks:criterion-failed:AC-01")]
    [InlineData(true, "checks-changed:docs/a.md")]
    public async Task WhatTheApprovedChecksFoundCannotBeApproved(bool isDifference, string reason)
    {
        var key = Save("evidence-approved", isDifference
            ? MakeApproved("correct.trx", 0, new CheckDifference("docs/a.md", DifferenceKind.New))
            : MakeApproved("faulty.trx", 2));

        var history = await HistoryAsync(key);
        Assert.False(history.CanApprove);
        Assert.Contains(reason, history.ApprovalBlockedBy);
        Assert.Contains(reason, Assert.IsType<SubmitState.NoLongerReady>(await ApproveAsync(key)).Reasons);
        Assert.False(File.Exists(Database));
        Assert.IsType<SubmitState.Saved>(await RejectAsync(key));
    }

    // Decisions 4 and approved checks 19: with nothing to say, they do not stop it.
    [Fact]
    public async Task ARunThatPassedTheApprovedChecksCanBeApproved()
    {
        var key = Save("evidence-approved", MakeApproved("correct.trx", 0));

        Assert.True((await HistoryAsync(key)).CanApprove);
        Assert.IsType<SubmitState.Saved>(await ApproveAsync(key));
    }

    // Decisions 5
    [Fact]
    public async Task AnEditWhileDecidingStopsTheApproval()
    {
        Assert.True((await HistoryAsync(ready)).CanApprove);
        File.WriteAllText(Path.Combine(root, "code.txt"), "edited");

        Assert.Equal([Reasons.Stale], Assert.IsType<SubmitState.NoLongerReady>(await ApproveAsync(ready)).Reasons);
        Assert.False(File.Exists(Database));
    }

    // Decisions 6
    [Fact]
    public async Task AnApprovalFollowsTheContentOfTheCode()
    {
        await ApproveAsync(ready);
        var code = Path.Combine(root, "code.txt");

        File.WriteAllText(code, "edited");
        var history = await HistoryAsync(ready);
        var approval = Assert.Single(history.Decisions);
        Assert.Equal(DecisionStanding.NoLongerApplies, approval.Standing);
        Assert.Equal([Reasons.Stale], approval.BlockedBy);
        Assert.Equal("Checked the boundary.", approval.Reason);
        Assert.False(history.CanApprove);

        File.Delete(code);
        approval = Assert.Single((await HistoryAsync(ready)).Decisions);
        Assert.Equal(DecisionStanding.Applies, approval.Standing);
        Assert.Empty(approval.BlockedBy);
    }

    // NuGet tool 17
    [Theory]
    [InlineData("bin/Rules.cs", true)]
    [InlineData("artifacts/Rules.cs", true)]
    [InlineData("code/bin/Rules.cs", false)]
    public async Task AnApprovalAlsoFollowsWhatGitShowsInTheFoldersOfABuild(string path, bool isFollowed)
    {
        await ApproveAsync(ready);
        if (!isFollowed) File.WriteAllText(Path.Combine(root, ".git/info/exclude"), "/artifacts/\n");

        Write(path, "new");
        if (isFollowed) Git("add", "--force", path);

        var history = await HistoryAsync(ready);
        Assert.Equal(DecisionStanding.NoLongerApplies, Assert.Single(history.Decisions).Standing);
        Assert.False(history.CanApprove);
    }

    // Decisions 7
    [Fact]
    public async Task ANewerDecisionReplacesTheEarlierOneAndKeepsIt()
    {
        await ApproveAsync(ready);
        await RejectAsync(ready);

        Assert.Equal([(HumanOutcome.Rejected, DecisionStanding.Applies), (HumanOutcome.Approved, DecisionStanding.Superseded)],
            (await HistoryAsync(ready)).Decisions.Select(item => (item.Outcome, item.Standing)));

        // Neither a rejection nor a superseded approval depends on the code.
        File.WriteAllText(Path.Combine(root, "code.txt"), "edited");
        var after = (await HistoryAsync(ready)).Decisions;
        Assert.Equal([DecisionStanding.Applies, DecisionStanding.Superseded], after.Select(item => item.Standing));
        Assert.All(after, item => Assert.Empty(item.BlockedBy));
    }

    // Decisions 8
    [Fact]
    public async Task TwoFilesOfOneRunKeepSeparateHistories()
    {
        var other = Save("evidence-other", Make(new Repository(root).Read(evidence.Inputs.CriteriaPath),
            Copy("fixtures/demo/links-missing-ac01.json"), new Repository(root).Read(Report)));
        await ApproveAsync(ready, "First");
        await RejectAsync(other, "Second");

        Assert.Equal("First", Assert.Single((await HistoryAsync(ready)).Decisions).Reason);
        Assert.Equal("Second", Assert.Single((await HistoryAsync(other)).Decisions).Reason);
        using var connection = Open();
        Assert.Equal(["same-id"], connection.Query<string>("SELECT DISTINCT run_id FROM decisions"));
    }

    // Decisions 9
    [Theory]
    [InlineData("UPDATE decisions SET reason = 'x'")]
    [InlineData("DELETE FROM decisions")]
    [InlineData("INSERT OR REPLACE INTO decisions SELECT id, decided_at_utc, evidence_sha256, run_id, 'rejected', 'x' FROM decisions")]
    public async Task TheDatabaseItselfRefusesToChangeARow(string sql)
    {
        await ApproveAsync(ready);
        using (var connection = Open())
        {
            Assert.Contains("insert-only", Assert.Throws<SqliteException>(() => connection.Execute(sql)).Message);
        }

        Assert.Equal(HumanOutcome.Approved, Assert.Single((await HistoryAsync(ready)).Decisions).Outcome);
    }

    // Decisions 10
    [Theory]
    [InlineData("damaged")]
    [InlineData("newer")]
    [InlineData("foreign")]
    [InlineData("locked")]
    public async Task AnUnusableDatabaseIsExplainedAndLeftAlone(string problem)
    {
        await ApproveAsync(ready);
        SqliteConnection? holder = null;
        switch (problem)
        {
            case "damaged": File.WriteAllText(Database, new string('x', 5000)); break;
            case "newer": using (var connection = Open()) connection.Execute("PRAGMA user_version = 2"); break;
            case "foreign":
                File.Delete(Database);
                using (var connection = Open()) connection.Execute("CREATE TABLE notes (text TEXT)");
                break;
            default:
                holder = Open();
                holder.Execute("BEGIN EXCLUSIVE");
                break;
        }

        using (holder)
        {
            var before = problem == "locked" ? null : File.ReadAllBytes(Database);
            // The run itself still loads: LoadAsync finds it before asking for its history.
            AssertSafe(Assert.IsType<ViewState<DecisionHistory>.Failed>(await LoadAsync(ready)).Message);
            AssertSafe(Assert.IsType<SubmitState.Failed>(await RejectAsync(ready)).Message);
            if (before is not null) Assert.Equal(before, File.ReadAllBytes(Database));
        }
    }

    // States: a database that cannot be written.
    [Fact]
    public async Task AFailedWriteKeepsTheHistoryReadable()
    {
        await ApproveAsync(ready);
        File.SetAttributes(Database, FileAttributes.ReadOnly);
        try
        {
            AssertSafe(Assert.IsType<SubmitState.Failed>(await RejectAsync(ready)).Message);
            Assert.Single((await HistoryAsync(ready)).Decisions);
        }
        finally
        {
            File.SetAttributes(Database, FileAttributes.Normal);
        }
    }

    // NuGet tool 18
    [Fact]
    public async Task AFolderThatCannotBeWrittenStillShowsTheRunsAndTheHistory()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess, "It needs permissions that apply.");
        await ApproveAsync(ready);
        var folder = Path.Combine(root, "artifacts");
        SetMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            AssertSafe(Assert.IsType<SubmitState.Failed>(await RejectAsync(ready)).Message);
            Assert.Equal(HumanOutcome.Approved, Assert.Single((await HistoryAsync(ready)).Decisions).Outcome);
        }
        finally
        {
            SetMode(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    // NuGet tool 18
    [Fact]
    public async Task DecisionsThatCannotBeReadStillShowTheRuns()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess, "It needs permissions that apply.");
        await ApproveAsync(ready);
        SetMode(Database, UnixFileMode.None);

        // LoadAsync finds the run before asking for its history.
        AssertSafe(Assert.IsType<ViewState<DecisionHistory>.Failed>(await LoadAsync(ready)).Message);
    }

    private static void SetMode(string path, UnixFileMode mode)
    {
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(path, mode);
    }

    // Decisions 11
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ALinkedDatabaseIsRefused(bool folder)
    {
        await ApproveAsync(ready);
        var summary = (await reader.LoadAsync()).Runs.Single().Summary;
        var original = folder ? Path.Combine(root, "artifacts") : Database;
        var moved = Path.Combine(root, "bin", "moved");
        Directory.CreateDirectory(Path.Combine(root, "bin"));
        if (folder) Directory.Move(original, moved); else File.Move(original, moved);
        if (folder) Directory.CreateSymbolicLink(original, moved); else File.CreateSymbolicLink(original, moved);
        var store = new DecisionStore(new Repository(root), TimeProvider.System);

        AssertSafe(Assert.IsType<ViewState<DecisionHistory>.Failed>(review.Load(summary)).Message);
        AssertSafe(Assert.Throws<DecisionStoreException>(() => store.Add(ready, "id", HumanOutcome.Rejected, "x")).Message);

        // A link to nowhere is not a missing file: following it would create the target.
        if (folder) return;
        File.Delete(moved);
        Assert.Throws<DecisionStoreException>(() => store.Read(ready));
        Assert.Throws<DecisionStoreException>(() => store.Add(ready, "id", HumanOutcome.Rejected, "x"));
        Assert.False(File.Exists(moved));
    }

    // Decisions 14
    [Theory]
    [InlineData("<b>\"it's\"</b> & 'x'); DROP TABLE decisions;-- @reason")]
    [InlineData("Line one\nLínea dos 🙂")]
    public async Task AReasonIsStoredAsTyped(string reason)
    {
        await RejectAsync(ready, reason);
        Assert.Equal(reason, Assert.Single((await HistoryAsync(ready)).Decisions).Reason);
    }

    [Fact]
    public async Task EvidenceThatIsGoneCannotBeDecided()
    {
        Assert.IsType<SubmitState.EvidenceGone>(await RejectAsync("../decisions.db"));
        File.Delete(Path.Combine(root, Folder, "evidence.json"));
        Assert.IsType<SubmitState.EvidenceGone>(await ApproveAsync(ready));
        Assert.False(File.Exists(Database));
    }

    // Decisions 18j: a screen that tells an older result does not use up the newer one, and cannot put the older one back over it.
    [Fact]
    public async Task ANewerUnsavedResultWaitsForItsOwnTelling()
    {
        File.WriteAllText(Path.Combine(root, "code.txt"), "edited");
        var older = await ApproveAsync(ready);
        Assert.Same(older, review.Untold(ready));
        File.Delete(Path.Combine(root, Folder, "evidence.json"));
        var newer = await ApproveAsync(ready);

        review.Told(ready, older);
        review.TellAgain(ready, older);
        Assert.Same(newer, review.Untold(ready));
        review.Told(ready, newer);
        Assert.Null(review.Untold(ready));
        review.TellAgain(ready, newer);
        Assert.Same(newer, review.Untold(ready));
    }

    // Decisions 18j: two submissions can fail for the same reason, and each one is told.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EqualUnsavedResultsAreToldSeparately(bool gone)
    {
        if (gone) File.Delete(Path.Combine(root, Folder, "evidence.json"));
        else TestFolder.Delete(Path.Combine(root, ".git"));
        var older = await ApproveAsync(ready);
        var newer = await ApproveAsync(ready);
        Assert.Equal(older, newer);

        review.Told(ready, older);
        Assert.Same(newer, review.Untold(ready));
        review.Told(ready, newer);
        Assert.Null(review.Untold(ready));
    }

    [Fact]
    public async Task ARepositoryThatCannotBeCheckedSavesNothing()
    {
        TestFolder.Delete(Path.Combine(root, ".git"));
        AssertSafe(Assert.IsType<SubmitState.Failed>(await RejectAsync(ready)).Message);
        Assert.False(File.Exists(Database));
    }

    // Creating the file and committing the schema are two steps. Stopping between them leaves an empty file.
    [Fact]
    public async Task AnEmptyFileMeansNoDecisions()
    {
        File.WriteAllBytes(Database, []);
        Assert.Empty((await HistoryAsync(ready)).Decisions);
        Assert.IsType<SubmitState.Saved>(await ApproveAsync(ready));
        Assert.Equal(1, Rows());
    }

    // Decisions 20. Nothing can stop a read halfway, so it is repeated: before the fix, about one in three of these failed.
    [Fact]
    public async Task AHistoryReadDuringTheFirstDecisionIsNotAProblem()
    {
        var store = new DecisionStore(new Repository(root), new FixedClock());
        for (var round = 0; round < 25; round++)
        {
            File.Delete(Database);
            var save = Task.Run(() => store.Add(ready, "id", HumanOutcome.Approved, "x"), TestContext.Current.CancellationToken);

            IReadOnlyList<SavedDecision> history = [];
            var clock = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                do
                {
                    clock.Restart();
                    history = store.Read(ready);
                }
                while (history.Count == 0 && !save.IsCompleted);
            }
            catch (DecisionStoreException error) when (
                error.InnerException is SqliteException { SqliteErrorCode: 5 } && clock.Elapsed >= TimeSpan.FromSeconds(1.5))
            {
                // Storage: a lock is reported after 2 seconds. That is not a defect, but it would hide one, so this does not pass.
                await save;
                Assert.Skip("The disk needs longer to save than a read waits.");
            }

            var saved = await save;
            if (history.Count > 0) Assert.Equal([saved], history);
            Assert.Equal([saved], store.Read(ready));
        }
    }

    [Fact]
    public async Task FirstDecisionsAtTheSameTimeAreAllKept()
    {
        var store = new DecisionStore(new Repository(root), TimeProvider.System);
        var saved = await Task.WhenAll(Enumerable.Range(0, 8).Select(index =>
            Task.Run(() => store.Add(ready, "id", HumanOutcome.Rejected, $"Reason {index}"))));

        Assert.Equal(Enumerable.Range(1, 8).Select(id => (long)id), saved.Select(row => row.Id).Order());
        Assert.Equal(Enumerable.Range(0, 8).Select(index => $"Reason {index}"), saved.Select(row => row.Reason).Order());
        Assert.Equal(saved.OrderByDescending(row => row.Id), store.Read(ready));
    }

    // Storage. The library alone tries again each 150 ms, so those that wait together try together and one gets in each time.
    // SQLite tries again sooner. It asks for the setting because a test of the speed would depend on the computer.
    [Theory]
    [InlineData(SqliteOpenMode.ReadWriteCreate)]
    [InlineData(SqliteOpenMode.ReadWrite)]
    public void SqliteItselfWaitsForALockedDatabase(SqliteOpenMode mode)
    {
        // To read, it has to be there.
        new DecisionStore(new Repository(root), TimeProvider.System).Add(ready, "id", HumanOutcome.Rejected, "Before");
        var open = typeof(DecisionStore).GetMethod("Open", BindingFlags.NonPublic | BindingFlags.Static)!;
        using var connection = (SqliteConnection)open.Invoke(null, [Database, mode])!;

        Assert.Equal(2000, connection.ExecuteScalar<long>("PRAGMA busy_timeout"));
    }

    // Storage. It uses its own thread, because with a busy pool the save could start late, or the lock could stay too long.
    [Fact]
    public void ASaveWaitsForADatabaseThatIsLockedForAMoment()
    {
        new DecisionStore(new Repository(root), TimeProvider.System).Add(ready, "id", HumanOutcome.Rejected, "Before");
        using var started = new ManualResetEventSlim();
        SavedDecision? saved = null;
        Exception? error = null;
        var save = new Thread(() =>
        {
            try
            {
                saved = new DecisionStore(new Repository(root), new SignallingClock(started))
                    .Add(ready, "id", HumanOutcome.Rejected, "Meanwhile");
            }
            catch (Exception exception)
            {
                error = exception;
            }
        });
        using (var holder = Open())
        {
            holder.Execute("BEGIN EXCLUSIVE");
            save.Start();
            Assert.True(started.Wait(TimeSpan.FromSeconds(30), Xunit.TestContext.Current.CancellationToken));
            // It is about to open the database. It ends here only if it does not wait.
            Assert.False(save.Join(TimeSpan.FromMilliseconds(300)), $"It did not wait: {error?.Message}");
        }

        save.Join();
        Assert.Null(error);
        Assert.Equal(2, saved!.Id);
    }

    // Decisions 20 and Storage. The file is empty and locked, as while the first decision is being saved.
    [Fact]
    public void AReadWaitsForADatabaseThatIsLockedForAMoment()
    {
        File.WriteAllBytes(Database, []);
        using var started = new ManualResetEventSlim();
        IReadOnlyList<SavedDecision>? history = null;
        Exception? error = null;
        var read = new Thread(() =>
        {
            try
            {
                started.Set();
                history = new DecisionStore(new Repository(root), TimeProvider.System).Read(ready);
            }
            catch (Exception exception)
            {
                error = exception;
            }
        });
        using (var holder = Open())
        {
            holder.Execute("BEGIN EXCLUSIVE");
            read.Start();
            Assert.True(started.Wait(TimeSpan.FromSeconds(30), Xunit.TestContext.Current.CancellationToken));
            Assert.False(read.Join(TimeSpan.FromMilliseconds(300)), $"It did not wait: {error?.Message}");
        }

        read.Join();
        Assert.Null(error);
        Assert.Empty(history!);
    }

    /// <summary>A save asks for the time right before it opens the database.</summary>
    private sealed class SignallingClock(ManualResetEventSlim asked) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            asked.Set();
            return base.GetUtcNow();
        }
    }

    // Storage: "retried for 2 seconds and then reported". The limits are wide, because a computer can be slow.
    [Fact]
    public void ADatabaseThatStaysLockedIsReportedAfterTheWait()
    {
        var store = new DecisionStore(new Repository(root), TimeProvider.System);
        store.Add(ready, "id", HumanOutcome.Rejected, "Before");
        using (var holder = Open())
        {
            holder.Execute("BEGIN EXCLUSIVE");
            AssertWaits(() => store.Read(ready));
            AssertWaits(() => store.Add(ready, "id", HumanOutcome.Rejected, "Never"));
        }

        Assert.Equal("Before", Assert.Single(store.Read(ready)).Reason);

        static void AssertWaits(Action action)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Assert.Contains("in use by another program", Assert.Throws<DecisionStoreException>(action).Message);
            Assert.InRange(clock.Elapsed, TimeSpan.FromSeconds(1.5), TimeSpan.FromSeconds(10));
        }
    }

    private void AssertSafe(string message)
    {
        Assert.NotEmpty(message);
        Assert.DoesNotContain(root, message);
        Assert.DoesNotContain("SQL", message, StringComparison.OrdinalIgnoreCase);
        // The panel adds this itself.
        Assert.DoesNotContain("Nothing was saved", message);
    }
}
