using System.Text;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Runs;

/// <param name="Inputs">What each run used, by evidence key.</param>
public sealed record RunSnapshot(IReadOnlyList<RunDetail> Runs, IReadOnlyList<UnreadableRun> Unreadable,
    IReadOnlyDictionary<string, RunInputs> Inputs);

public class RunReader(Repository repository)
{
    public virtual async Task<RunSnapshot> LoadAsync()
    {
        var checker = await EvidenceChecker.CaptureAsync(repository);
        var runs = new Dictionary<string, RunDetail>();
        var inputs = new Dictionary<string, RunInputs>();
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
                    (runs[file.Sha256], inputs[file.Sha256]) = ReadRun(file, checker);
                }
            }
            catch (ToolException error) when (error.Failure is ToolFailure.NotUtf8 or ToolFailure.NoAccess)
            {
                // Its path can be of another file than the evidence, so without the end nobody knows what to correct.
                unreadable.Add(new(path, Excerpt(error.Message, repository.Root, LoadFailure.LongestPath + MaxExcerptLength)));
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
            .ThenBy(run => run.Summary.Key, StringComparer.Ordinal)], unreadable, inputs);
    }

    private (RunDetail Detail, RunInputs Inputs) ReadRun(SourceFile file, EvidenceChecker checker)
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
            evidence.Decision, check.Decision, evidence.Approved?.Revision);

        CriterionView Project(CriterionResult item)
        {
            var rule = text?.GetValueOrDefault(item.CriterionId);
            return new(item.CriterionId,
                rule is null ? null : new(rule.Title, rule.Given, rule.When, rule.Then),
                item.Status, [.. item.Tests.Select(Shorten)],
                [.. item.UnlistedCases.Select(name => HidePaths(name, repository.Root))]);
        }

        LinkedTest Shorten(LinkedTest test) => test with
        {
            TestId = HidePaths(test.TestId, repository.Root),
            Message = test.Message is null ? null : Excerpt(test.Message, repository.Root),
            Expected = test.Expected is null ? null : HidePaths(test.Expected, repository.Root),
            Observed = test.Observed is null ? null : HidePaths(test.Observed, repository.Root),
        };

        return (new(summary, evidence.Inputs.TrxPath, [.. evidence.Criteria.Select(Project)]),
            new(subject?.TreeSha256, evidence.Inputs.CriteriaSha256, evidence.Inputs.LinksSha256, check.Report?.Sha256));
    }

    private const int MaxExcerptLength = 500;
    private const int LongestEscape = 6;
    private static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <summary>Shortens the repository root and the home folder. Everything else stays verbatim.</summary>
    public static string HidePaths(string text, string root)
    {
        if (root.Length > 1) text = text.Replace(root, ".", StringComparison.Ordinal);
        return Home.Length > 1 ? text.Replace(Home, "~", StringComparison.Ordinal) : text;
    }

    public static string Excerpt(string text, string root, int maxLength = MaxExcerptLength)
    {
        // Core already cut long messages, perhaps in the middle of one of those paths. The root goes
        // first, because shortening the home folder would hide the start of a root inside it.
        var cut = text.Length > maxLength - LongestEscape;
        if (cut) text = HideCutPath(text, root, ".");
        text = HidePaths(text, root);
        if (cut) text = HideCutPath(text, Home, "~");

        var result = new StringBuilder();
        foreach (var rune in text.EnumerateRunes())
        {
            var value = Rune.IsControl(rune) && rune.Value != '\n' ? $"\\u{rune.Value:X4}" : rune.ToString();
            if (result.Length + value.Length > maxLength) break;
            result.Append(value);
        }
        return result.ToString();
    }

    // Ignores a cut that shows only the parent folder, such as "/Users/".
    private static string HideCutPath(string text, string folder, string replacement)
    {
        var parent = Path.GetDirectoryName(folder)?.TrimEnd(Path.DirectorySeparatorChar).Length ?? 0;
        for (var length = folder.Length - 1; length > parent + 1; length--)
        {
            if (text.EndsWith(folder[..length], StringComparison.Ordinal)) return text[..^length] + replacement;
        }

        return text;
    }
}
