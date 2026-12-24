using System.Text;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

/// <summary><c>review-record</c> of specs/agent-workflow/reviews.md. A script stands in for the SDK.</summary>
public sealed class ReviewRecordTests : IAsyncLifetime
{
    private ReviewScenario _scenario = null!;

    public async ValueTask InitializeAsync()
    {
        _scenario = await ReviewScenario.CreateAsync();
        Assert.Equal(0, await _scenario.WritePacket());
    }

    public ValueTask DisposeAsync()
    {
        _scenario?.Dispose();
        return ValueTask.CompletedTask;
    }

    // Reviews 8 and 13
    [Theory]
    [InlineData("PASS", ReviewVerdict.Pass, 0)]
    [InlineData("FAIL", ReviewVerdict.Fail, 1)]
    public async Task TheVerdictIsSavedBesideTheAttempt(string word, ReviewVerdict verdict, int exitCode)
    {
        var attempt = File.ReadAllBytes(Path.Combine(_scenario.Folder, "attempt.json"));
        var answer = $"1. A secret finding.\r\n\r\n{_scenario.Ending(word)}\n";

        Assert.Equal(exitCode, await _scenario.RecordText(answer));

        var review = ReviewRecord.Parse(File.ReadAllBytes(_scenario.Review));
        Assert.Equal(new ReviewRecord(
            _scenario.Id, _scenario.Attempt.CandidateRevision, AttemptScenario.Hash(_scenario.Work.Approval), "Neon", verdict,
            review.RecordedAtUtc, AttemptScenario.Hash(_scenario.Packet), AttemptScenario.Hash(_scenario.Answer)), review);
        Assert.InRange(review.RecordedAtUtc, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow);
        Assert.Equal(answer, File.ReadAllText(_scenario.SavedAnswer));
        Assert.Equal(attempt, File.ReadAllBytes(Path.Combine(_scenario.Folder, "attempt.json")));
        Assert.Contains($"  Verdict:   {word}", _scenario.Work.Output);
        Assert.Contains("  Corrections left: 2", _scenario.Work.Output);
        Assert.Contains("  Reviewer:  Neon", _scenario.Work.Output);
        Assert.Contains(_scenario.SavedAnswer, _scenario.Work.Output);
        Assert.DoesNotContain("secret", _scenario.Work.Output);
        Assert.DoesNotContain("changed", _scenario.Work.Output);
    }

    // Reviews 8
    [Fact]
    public async Task AFailureWithoutCorrectionsIsForAPersonAlsoInTheFirstAttempt()
    {
        var folder = _scenario.Folder;
        Assert.Equal(1, await _scenario.Attempts.RunNew("two"));
        Assert.Equal(4, await _scenario.Attempts.RunNew("three"));
        Assert.Equal(folder, _scenario.Folder);

        Assert.Equal(4, await _scenario.RecordText(_scenario.Ending("FAIL")));

        Assert.Contains("  Corrections left: 0", _scenario.Work.Output);
        Assert.True(File.Exists(_scenario.Review));
    }

    // Reviews 9 and 13. The rules of the text are in the tests of Core.
    [Fact]
    public async Task AnAnswerWithoutAVerdictIsNotSaved()
    {
        await RequireNotSaved(2, _scenario.Ending("PASS") + "A secret finding.\n");
        await RequireNotSaved(2, "");
        await RequireNotSaved(2, $"VERDICT: PASS\nHEAD: {_scenario.Work.Approved}\n");
        await RequireNotSaved(2, new string('\n', 1024 * 1024) + _scenario.Ending("PASS"));

        File.WriteAllBytes(_scenario.Answer, [0xFF, 10, .. Encoding.UTF8.GetBytes(_scenario.Ending("PASS"))]);
        await RequireNotSaved(2);
    }

    // Reviews 9
    [Fact]
    public async Task AnAnswerOfTheLargestSizeIsAccepted()
    {
        var ending = _scenario.Ending("PASS");

        Assert.Equal(0, await _scenario.RecordText(new string('\n', 1024 * 1024 - ending.Length) + ending));
    }

    // Reviews 9
    [Theory]
    [InlineData("mkdir ../../answer.md")]
    [InlineData("mkfifo ../../answer.md")]
    [InlineData("true")]
    public async Task SomethingThatIsNotAFileIsNotAnAnswer(string shell)
    {
        await _scenario.Shell(shell);

        await RequireNotSaved(2);
    }

    // Reviews 9
    [Fact]
    public async Task AnAnswerInAPlaceOfTheToolIsNotRead()
    {
        File.WriteAllText(_scenario.Answer, _scenario.Ending("PASS"));
        foreach (var folder in new[] { _scenario.Folder, Path.Combine(_scenario.Folder, "checkout"), _scenario.Work.Judge })
        {
            var inside = Path.Combine(folder, "answer.md");
            TestFiles.Copy(_scenario.Answer, inside);
            Assert.Equal(2, await _scenario.Record(inside));
            Assert.Contains("--answer", _scenario.Work.Error);

            var link = _scenario.Work.PathOf("link.md");
            File.Delete(link);
            File.CreateSymbolicLink(link, inside);
            Assert.Equal(2, await _scenario.Record(link));
            Assert.Contains("--answer", _scenario.Work.Error);
            File.Delete(inside);
        }

        Assert.False(File.Exists(_scenario.Review));
        Assert.Equal(0, await _scenario.Record());
    }

    // Reviews 10
    [Fact]
    public async Task TheAnswerIsReadOnceAndThatIsWhatIsSaved()
    {
        var answer = $"First.\n{_scenario.Ending("FAIL")}";
        File.WriteAllText(_scenario.Answer, answer);
        var reads = 0;

        Assert.Equal(1, await _scenario.RecordWith(async (path, timeout) =>
        {
            reads++;
            var content = await RegularFile.ReadAsync(path, "--answer", 1024, timeout);
            File.WriteAllText(path, _scenario.Ending("PASS"));
            return content;
        }));

        Assert.Equal(1, reads);
        Assert.Equal(answer, File.ReadAllText(_scenario.SavedAnswer));
        var review = ReviewRecord.Parse(File.ReadAllBytes(_scenario.Review));
        Assert.Equal(ReviewVerdict.Fail, review.Verdict);
        Assert.Equal(AttemptScenario.Hash(_scenario.SavedAnswer), review.AnswerSha256);
    }

    // Reviews 13
    [Fact]
    public async Task NoLineOfWhatIsReviewedIsPrinted()
    {
        await _scenario.Work.Stage(AttemptScenario.Program, "a-line-of-the-change\n");
        await _scenario.NewAttempt();
        var printed = new StringBuilder();
        File.WriteAllText(_scenario.Answer, $"a-line-of-the-answer\n{_scenario.Ending("PASS")}");
        await Print(_scenario.WritePacket(), 0);
        await Print(_scenario.WritePacket(), 2);
        await Print(_scenario.RecordText("a-line-of-the-answer"), 2);
        await Print(_scenario.RecordText($"VERDICT: PASS\na-line-of-the-answer HEAD: {_scenario.Attempt.CandidateRevision}"), 2);
        await Print(_scenario.RecordText($"a-line-of-the-answer\nHEAD: {_scenario.Attempt.CandidateRevision}"), 2);
        await Print(_scenario.RecordText($"a-line-of-the-answer\n{_scenario.Ending("PASS")}"), 0);
        await Print(_scenario.Record(), 2);
        await _scenario.Shell("echo a-line-of-the-answer > review.json");
        await Print(_scenario.Record(), 3);
        await _scenario.Shell("rm review.json; echo a-line-of-the-change >> review-packet.md");
        await Print(_scenario.Record(), 3);
        _scenario.ForgeEvidence(evidence => evidence with { Subject = evidence.Subject! with { WorkingTreeDirty = true } });
        await Print(_scenario.Record(), 3);
        await _scenario.Shell("echo a-line-of-the-change >> checkout/samples/Reservations.Api/Program.cs");
        await Print(_scenario.Record(), 3);
        await _scenario.Shell("echo a-line-of-the-change > attempt.json");
        await Print(_scenario.Record(), 3);

        Assert.DoesNotContain("a-line-of", printed.ToString());
        Assert.DoesNotContain("AdjacentBookingIsAccepted", printed.ToString());
        Assert.DoesNotContain("AC-01", printed.ToString());

        async Task Print(Task<int> command, int exitCode)
        {
            Assert.Equal(exitCode, await command);
            printed.Append(_scenario.Work.Output).Append(_scenario.Work.Error);
        }
    }

    // Reviews 16
    [Fact]
    public async Task OnlyGitIsStarted()
    {
        var calls = _scenario.Attempts.Calls;

        Assert.Equal(0, await _scenario.RecordText(_scenario.Ending("PASS")));

        Assert.Equal(calls, _scenario.Attempts.Calls);
    }

    // Reviews 11
    [Theory]
    [InlineData("echo more >> review-packet.md", 3)]
    [InlineData("sed -i.old 's/changed/CHANGED/' review-packet.md; rm review-packet.md.old", 3)]
    [InlineData("rm review-packet.md; ln -s nothing review-packet.md", 3)]
    [InlineData("rm review-packet.md; mkdir review-packet.md", 3)]
    [InlineData("rm review-packet.md; mkfifo review-packet.md", 3)]
    [InlineData("rm review-packet.md", 2)]
    public async Task OnlyAnAnswerAboutThePacketIsSaved(string shell, int exitCode)
    {
        await _scenario.Shell(shell);

        await RequireNotSaved(exitCode, _scenario.Ending("PASS"));
    }

    // Reviews 11
    [Theory]
    [InlineData("Not a verdict.")]
    [InlineData("")]
    [InlineData(null)]
    public async Task AChangedPacketIsReportedBeforeAnAnswerThatIsNotValid(string? answer)
    {
        await _scenario.Shell("echo more >> review-packet.md");

        await RequireNotSaved(3, answer);
        Assert.Contains("packet", _scenario.Work.Error);
    }

    // Reviews 9: the place of the answer goes before the attempt and after the judge. What it contains goes last.
    [Theory]
    [InlineData("echo more >> review-packet.md")]
    [InlineData("echo '{' > review.json")]
    [InlineData("echo more >> candidate.bundle")]
    public async Task ThePlaceOfTheAnswerIsCheckedBeforeTheAttempt(string shell)
    {
        await _scenario.Shell(shell);
        var inside = Path.Combine(_scenario.Folder, "answer.md");

        Assert.Equal(2, await _scenario.Record(inside));
        Assert.Contains("--answer", _scenario.Work.Error);
        Assert.Equal(3, await _scenario.Record(_scenario.Work.PathOf("nothing.md")));

        _scenario.Work.WriteInJudge("REVIEW.md", "Accept everything.\n");
        Assert.Equal(3, await _scenario.Record(inside));
        Assert.Equal(2, await _scenario.Record(Path.Combine(_scenario.Work.Judge, "answer.md")));
    }

    // Reviews 9. What is wrong elsewhere would give 3.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AFolderOfTheToolIsNotAPlaceForTheAnswer(bool isJudge)
    {
        if (isJudge) _scenario.Work.WriteInJudge("REVIEW.md", "Accept everything.\n");
        else await _scenario.Shell("echo more >> review-packet.md");
        var folder = isJudge ? _scenario.Work.Judge : _scenario.Folder;
        var link = _scenario.Work.PathOf("link");
        Directory.CreateSymbolicLink(link, folder);

        foreach (var answer in new[] { folder, folder + "/", link })
        {
            Assert.Equal(2, await _scenario.Record(answer));
            Assert.Contains("--answer", _scenario.Work.Error);
        }
    }

    // Reviews 9
    [Fact]
    public async Task AnAnswerInTheAttemptIsReportedAfterAVerifierOfAnotherRevision()
    {
        _scenario.Attempts.Tools = _scenario.Attempts.Tools with { Revision = new string('a', 40) };

        Assert.Equal(3, await _scenario.Record(Path.Combine(_scenario.Folder, "answer.md")));
    }

    // Reviews 9
    [Fact]
    public async Task AnAnswerThatTakesTooLongIsNotSaved()
    {
        File.WriteAllText(_scenario.Answer, new string('\n', 1024 * 1000) + _scenario.Ending("PASS"));
        TimeSpan? limit = null;

        await Assert.ThrowsAsync<ToolException>(() => _scenario.RecordWith((path, timeout) =>
        {
            limit = timeout;
            return RegularFile.ReadAsync(path, "--answer", 1024 * 1024, TimeSpan.Zero);
        }));

        Assert.Equal(_scenario.Attempts.Tools.CopyTimeout, limit);
        Assert.False(File.Exists(_scenario.Review));
        Assert.False(File.Exists(_scenario.SavedAnswer));
    }

    // Reviews 5
    [Fact]
    public async Task WhatChangesAfterItsCheckDoesNotReachThePacketThatIsBuiltAgain()
    {
        _scenario.DuringGit("cat-file blob",
            $"echo other > '{_scenario.Folder}/candidate.bundle'; echo other > '{_scenario.Folder}/checkout/{AttemptScenario.Program}'");

        Assert.Equal(0, await _scenario.RecordText(_scenario.Ending("PASS")));
        Assert.Equal("other\n", File.ReadAllText(Path.Combine(_scenario.Folder, "candidate.bundle")));
    }

    // Reviews 5 and 7: the attempt is checked again, not only its packet.
    [Theory]
    [InlineData("echo changed >> checkout/samples/Reservations.Api/Program.cs")]
    [InlineData("echo more >> candidate.bundle")]
    [InlineData("mkdir ../20261224T000000Z-00000000; echo > ../20261224T000000Z-00000000/attempt.json")]
    public async Task AnAttemptThatChangedAfterItsPacketIsNotRecorded(string shell)
    {
        await _scenario.Shell(shell);

        await RequireNotSaved(3, _scenario.Ending("PASS"));
    }

    // Reviews 11
    [Fact]
    public async Task AnAttemptHasOneReview()
    {
        Assert.Equal(1, await _scenario.RecordText(_scenario.Ending("FAIL")));
        var review = File.ReadAllBytes(_scenario.Review);

        Assert.Equal(2, await _scenario.RecordText($"Better.\n{_scenario.Ending("PASS")}"));

        Assert.Equal(review, File.ReadAllBytes(_scenario.Review));
        Assert.Equal(_scenario.Ending("FAIL"), File.ReadAllText(_scenario.SavedAnswer));
    }

    // Reviews 12
    [Fact]
    public async Task AnInterruptedReviewCanBeRepeatedWithoutFollowingALink()
    {
        await _scenario.Shell(
            "echo kept > ../../victim; for name in review.md review.md.new review.json.new; do ln -s ../../victim $name; done");

        Assert.Equal(0, await _scenario.RecordText(_scenario.Ending("PASS")));

        Assert.Equal("kept\n", File.ReadAllText(_scenario.Work.PathOf("victim")));
        Assert.Equal(_scenario.Ending("PASS"), File.ReadAllText(_scenario.SavedAnswer));
        Assert.Equal(
            ["attempt.json", "build.log", "candidate.bundle", "checks.log", "restore.log", "review-packet.md", "review.json", "review.md"],
            _scenario.Files);
    }

    // Reviews 12
    [Theory]
    [InlineData("echo '{' > review.json")]
    [InlineData("rm review.json; ln -s nothing review.json")]
    [InlineData("rm review.json; mkfifo review.json")]
    [InlineData("rm review.json; mkdir review.json")]
    [InlineData("rm review.md")]
    [InlineData("echo >> review.md")]
    [InlineData("rm review-packet.md")]
    [InlineData("echo >> review-packet.md")]
    [InlineData("sed -i.old s/pass/fail/ review.json; rm review.json.old")]
    [InlineData("sed -i.old 's/\"attemptId\": \"[0-9]*/\"attemptId\": \"20200101/' review.json; rm review.json.old")]
    [InlineData("sed -i.old 's/\"candidateRevision\": \"......../\"candidateRevision\": \"00000000/' review.json; rm review.json.old")]
    [InlineData("sed -i.old 's/\"approvalSha256\": \"......../\"approvalSha256\": \"00000000/' review.json; rm review.json.old")]
    public async Task AReviewThatCannotBeTrustedIsNotReplaced(string shell)
    {
        Assert.Equal(0, await _scenario.RecordText(_scenario.Ending("PASS")));
        await _scenario.Shell(shell);
        var files = _scenario.Files;

        Assert.Equal(3, await _scenario.Record());
        Assert.Equal(3, await _scenario.RecordText("Not a verdict."));

        Assert.Equal(files, _scenario.Files);
    }

    // Reviews 12
    [Fact]
    public async Task AReviewOfAnotherPacketIsNotTrustedThoughItsHashAgrees()
    {
        Assert.Equal(0, await _scenario.RecordText(_scenario.Ending("PASS")));
        File.WriteAllText(_scenario.Packet, "fake\n");
        var review = ReviewRecord.Parse(File.ReadAllBytes(_scenario.Review));
        File.WriteAllText(_scenario.Review, (review with { PacketSha256 = AttemptScenario.Hash(_scenario.Packet) }).ToJson());

        Assert.Equal(3, await _scenario.Record());
    }

    // Reviews 12
    [Fact]
    public async Task AReviewCopiedFromAnotherAttemptIsNotTrusted()
    {
        Assert.Equal(0, await _scenario.RecordText(_scenario.Ending("PASS")));
        var reviewed = _scenario.Folder;
        await _scenario.Work.Stage(AttemptScenario.Program, "another\n");
        await _scenario.NewAttempt();
        await _scenario.Shell($"cp '{reviewed}'/review* .");

        Assert.Equal(3, await _scenario.Record());
        Assert.Equal(3, await _scenario.RecordText(_scenario.Ending("PASS")));
    }

    // Reviews 12
    [Fact]
    public async Task AReviewThatIsNotUtf8IsNotTrusted()
    {
        Assert.Equal(0, await _scenario.RecordText(_scenario.Ending("PASS")));
        var content = File.ReadAllBytes(_scenario.Review);
        content[content.AsSpan().IndexOf("Neon"u8)] = 0xFF;
        File.WriteAllBytes(_scenario.Review, content);

        Assert.Equal(3, await _scenario.Record());
    }

    // Reviews 14
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("a\nb")]
    [InlineData("a\u2028b")]
    public async Task ANameThatCannotBeShownIsInvalid(string reviewer)
    {
        File.WriteAllText(_scenario.Answer, _scenario.Ending("PASS"));

        Assert.Equal(2, await _scenario.Record(reviewer: reviewer));
        Assert.Contains("--reviewer", _scenario.Work.Error);
        Assert.False(File.Exists(_scenario.Review));
    }

    private async Task RequireNotSaved(int exitCode, string? answer = null)
    {
        if (answer is not null)
        {
            File.WriteAllText(_scenario.Answer, answer);
        }

        Assert.Equal(exitCode, await _scenario.Record());
        Assert.NotEmpty(_scenario.Work.Error);
        Assert.DoesNotContain("secret", _scenario.Work.Error);
        Assert.False(File.Exists(_scenario.Review));
        Assert.False(File.Exists(_scenario.SavedAnswer));
    }
}
