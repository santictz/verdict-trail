using System.Text;
using VerdictTrail.Core;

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

        var review = ReviewRecord.Parse(File.ReadAllText(_scenario.Review));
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
            File.Copy(_scenario.Answer, inside);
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
    public async Task WhatIsSavedIsWhatWasRead()
    {
        var answer = $"First.\n{_scenario.Ending("FAIL")}";
        File.WriteAllText(_scenario.Answer, answer);
        var attempt = await _scenario.ReadForReview();
        var read = await RegularFile.ReadAsync(_scenario.Answer, "--answer", 1024, TimeSpan.FromSeconds(10));
        File.WriteAllText(_scenario.Answer, _scenario.Ending("PASS"));

        var review = await ReviewRecordCommand.SaveAsync(attempt, "Neon", read);

        Assert.Equal(ReviewVerdict.Fail, review.Verdict);
        Assert.Equal(answer, File.ReadAllText(_scenario.SavedAnswer));
        Assert.Equal(AttemptScenario.Hash(_scenario.SavedAnswer), review.AnswerSha256);
        Assert.Equal(review, ReviewRecord.Parse(File.ReadAllText(_scenario.Review)));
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
