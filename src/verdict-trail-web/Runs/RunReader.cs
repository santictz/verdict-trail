using System.Text;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Runs;

public sealed record RunSnapshot(IReadOnlyList<RunDetail> Runs, IReadOnlyList<UnreadableRun> Unreadable);

public sealed class RunReader(Repository repository)
{
    public async Task<RunSnapshot> LoadAsync()
    {
        var checker = await EvidenceChecker.CaptureAsync(repository);
        var runs = new Dictionary<string, RunDetail>();
        var unreadable = new List<UnreadableRun>();
        foreach (var (path, problem) in repository.EvidencePaths())
        {
            if (problem is not null)
            {
                unreadable.Add(new(path, problem));
                continue;
            }

            try
            {
                var file = repository.Read(path);
                if (!runs.ContainsKey(file.Sha256))
                {
                    runs.Add(file.Sha256, ReadDetail(file, checker));
                }
            }
            catch (InvalidInputException error)
            {
                unreadable.Add(new(path, Excerpt(error.Message, repository.Root)));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
            {
                unreadable.Add(new(path, "Cannot read this evidence or one of its inputs."));
            }
        }

        return new([.. runs.Values.OrderByDescending(run => run.Summary.CreatedAtUtc)
            .ThenBy(run => run.Summary.Key, StringComparer.Ordinal)], unreadable);
    }

    private RunDetail ReadDetail(SourceFile file, EvidenceChecker checker)
    {
        var evidence = Evidence.Parse(file.Text);
        if (evidence.Decision.Reasons.Any(string.IsNullOrWhiteSpace) ||
            evidence.Criteria.Any(c => c is null || c.Tests.Any(test => test is null) ||
                c.UnlistedCases.Any(string.IsNullOrWhiteSpace)))
            throw new InvalidInputException("Invalid entry in evidence.");

        var check = checker.Check(evidence);
        var text = check.Criteria is null ? null :
            Specification.ReadCriteria(check.Criteria.Text).ToDictionary(c =>
                c?.Id ?? throw new InvalidInputException("Missing criterion."));
        var subject = evidence.Subject;
        var summary = new RunSummary(file.Sha256, evidence.RunId, evidence.CreatedAtUtc, evidence.Source,
            subject?.Commit, subject?.WorkingTreeDirty ?? false, subject?.Variant,
            evidence.Inputs.SpecVersion, evidence.Inputs.LinksPath,
            check.Report is null ? null : TrxReader.Read(new MemoryStream(check.Report.Content)).Count,
            evidence.Criteria.Count(c => c.Status == CriterionStatus.Passed), evidence.Criteria.Count,
            evidence.Decision, check.Decision);

        CriterionView Project(CriterionResult item)
        {
            var rule = text?.GetValueOrDefault(item.CriterionId);
            return new(item.CriterionId,
                rule is null ? null : new(rule.Title, rule.Given, rule.When, rule.Then),
                item.Status, [.. item.Tests.Select(test => test.Message is null ? test :
                    test with { Message = Excerpt(test.Message, repository.Root) })], item.UnlistedCases);
        }

        return new(summary, evidence.Inputs.TrxPath, [.. evidence.Criteria.Select(Project)]);
    }

    public static string Excerpt(string text, string root)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        text = text.Replace(root, ".", StringComparison.Ordinal);
        if (home.Length > 0) text = text.Replace(home, "~", StringComparison.Ordinal);
        var result = new StringBuilder();
        foreach (var rune in text.EnumerateRunes())
        {
            var value = Rune.IsControl(rune) ? $"\\u{rune.Value:X4}" : rune.ToString();
            if (result.Length + value.Length > 500) break;
            result.Append(value);
        }
        return result.ToString();
    }
}
