namespace VerdictTrail.Core;

public enum DifferenceKind
{
    /// <summary>The criteria or the links, when they only grew. It does not block.</summary>
    Specification,

    /// <summary>A new test, which the approved run does not have. It does not block.</summary>
    NewTest,
    Changed,
    Deleted,
    New,
}

/// <summary>A file that is not as it was approved and is not code.</summary>
/// <param name="Path">Escaped, so that it stays on one line and no other path gives the same text.</param>
public sealed record CheckDifference(string Path, DifferenceKind Kind)
{
    public bool Blocks => Kind is not (DifferenceKind.Specification or DifferenceKind.NewTest);
}

/// <summary>The rules that tell code from checks when the working tree is compared with an approved revision.</summary>
public sealed class ApprovedChecks
{
    private readonly AgentScope _scope;
    private readonly string _criteriaPath;
    private readonly string _linksPath;
    private readonly string _suiteFolder;

    /// <param name="suitePath">The suite of the approved links.</param>
    /// <exception cref="InvalidInputException">An allowed path would open the suite, the criteria or the links.</exception>
    public ApprovedChecks(AgentScope scope, string criteriaPath, string linksPath, string suitePath)
    {
        _scope = scope;
        _criteriaPath = criteriaPath;
        _linksPath = linksPath;
        _suiteFolder = FolderOf(suitePath);
        RequireClosed(scope.AllowedPaths, criteriaPath, linksPath, suitePath);
    }

    /// <summary>The folder with a final slash, or nothing for the root.</summary>
    public static string FolderOf(string path) => path[..(path.LastIndexOf('/') + 1)];

    /// <exception cref="InvalidInputException">
    /// An allowed path would open the suite, the criteria or the links, or one of those three is not a plain path.
    /// </exception>
    public static void RequireClosed(IReadOnlyList<string> allowedPaths, string criteriaPath, string linksPath, string suitePath)
    {
        // Written in another way, the same path would not look like the one that is allowed.
        if (new[] { criteriaPath, linksPath, suitePath }.FirstOrDefault(path => path.Split('/').Any(AgentScope.IsUnsafeName)) is { } unclear)
        {
            throw new InvalidInputException($"'{unclear}' must be a path without '.', '..' or empty names.");
        }

        var suite = FolderOf(suitePath);
        foreach (var allowed in allowedPaths)
        {
            // Ignoring case, because on some systems both names are the same folder.
            if (suite.StartsWith(allowed, StringComparison.OrdinalIgnoreCase)
                || allowed.StartsWith(suite, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidInputException($"approval: '{allowed}' would open the folder of the suite '{suitePath}'.");
            }

            if (new[] { criteriaPath, linksPath }.FirstOrDefault(
                path => path.StartsWith(allowed, StringComparison.OrdinalIgnoreCase)) is { } opened)
            {
                throw new InvalidInputException($"approval: '{allowed}' would open '{opened}'.");
            }
        }
    }

    /// <summary>Whether the change is code, which both runs take from the disk.</summary>
    public bool IsCode(TreeChange change) => _scope.IsAllowed(change);

    /// <summary>Every change that is not code, by the bytes of its path.</summary>
    /// <param name="onlyGrew">Whether the current specification is the approved one with something more.</param>
    public IReadOnlyList<CheckDifference> Classify(IEnumerable<TreeChange> changes, bool onlyGrew) =>
    [
        .. changes
            .Where(change => !IsCode(change))
            .OrderBy(change => change.Path, PrintedPath.ByBytes)
            .Select(change => new CheckDifference(PrintedPath.Of(change.Path), KindOf(change, onlyGrew))),
    ];

    /// <summary>
    /// Whether the current specification keeps each approved criterion as it was, with the same tests and cases, and the suite.
    /// </summary>
    public static bool OnlyGrew(Specification approved, Specification current)
    {
        var criteria = current.Criteria.ToDictionary(criterion => criterion.Id);
        return approved.Suite == current.Suite
            && approved.Criteria.All(criterion =>
                criteria.GetValueOrDefault(criterion.Id) == criterion
                && AreSame(approved.TestsFor(criterion.Id), current.TestsFor(criterion.Id)));
    }

    /// <summary>Whether it can be a new test of the suite in that folder.</summary>
    internal static bool IsNewTest(TreeChange change, string suiteFolder) =>
        change.OldMode == TreeChange.AbsentMode
        && AgentScope.ReadOrdinaryPath(change) is { } path
        && path.StartsWith(suiteFolder, StringComparison.Ordinal)
        && path.EndsWith(".cs", StringComparison.Ordinal);

    private DifferenceKind KindOf(TreeChange change, bool onlyGrew) => change switch
    {
        { OldMode: TreeChange.RegularFileMode, NewMode: TreeChange.RegularFileMode }
            when onlyGrew && AgentScope.ReadOrdinaryPath(change) is { } path && (path == _criteriaPath || path == _linksPath) =>
            DifferenceKind.Specification,
        _ when IsNewTest(change, _suiteFolder) => DifferenceKind.NewTest,
        { OldMode: TreeChange.AbsentMode } => DifferenceKind.New,
        { NewMode: TreeChange.AbsentMode } => DifferenceKind.Deleted,
        _ => DifferenceKind.Changed,
    };

    private static bool AreSame(IReadOnlyList<TestLink> approved, IReadOnlyList<TestLink> current)
    {
        var tests = current.ToDictionary(test => test.Name, test => test.Cases);
        return approved.Count == current.Count
            && approved.All(test => tests.TryGetValue(test.Name, out var cases)
                && (test.Cases is null || cases is null
                    ? test.Cases is null && cases is null
                    : test.Cases.Count == cases.Count && test.Cases.ToHashSet().SetEquals(cases)));
    }
}
