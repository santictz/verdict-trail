using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace VerdictTrail.Core;

/// <summary>One path that differs between two trees, as Git reports it. A mode of 000000 means that it does not exist.</summary>
/// <param name="Path">The bytes that Git gave, because decoding them could make two paths equal.</param>
public sealed record TreeChange(string OldMode, string NewMode, byte[] Path)
{
    public const string AbsentMode = "000000";
    public const string RegularFileMode = "100644";
}

/// <summary>What a person approved: a revision, and the only folders where an agent may change code.</summary>
public sealed partial class AgentScope
{
    private const int SupportedSchemaVersion = 1;

    internal static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private AgentScope(ApprovalFile approval)
    {
        ApprovedRevision = approval.ApprovedRevision;
        AllowedPaths = approval.AllowedPaths;
    }

    public string ApprovedRevision { get; }

    public PortableInputs? Portable { get; private init; }

    /// <summary>Only guard and attempt accept external verifier pins.</summary>
    public static AgentScope ParseForJudge(string json)
    {
        if (StrictJson.Version(json, "approval", 1, 2) == 1) return Parse(json);

        var file = StrictJson.Deserialize<PortableFile>(json, "approval");
        if (!IsRevision(file.ApprovedRevision) || !IsRevision(file.ToolRevision))
        {
            throw new InvalidInputException("approval: both revisions must be full commit SHAs in lowercase.");
        }

        RequireFolders(file.AllowedPaths, "approval");
        var scope = new AgentScope(new ApprovalFile(2, file.ApprovedRevision, file.AllowedPaths))
        {
            Portable = new PortableInputs(file.ToolRevision, file.Criteria, file.Links, file.SharedChecks),
        };
        scope.RequireProtected(file.ProtectedPaths);
        foreach (var path in new[] { file.Criteria, file.Links, file.SharedChecks })
        {
            if (!IsPortablePath(path) || scope.Opens($"{path}/"))
            {
                throw new InvalidInputException($"approval: '{path}' must be a plain repository path outside the allowed folders.");
            }
        }

        return scope;
    }

    public static bool IsPortablePath(string path) =>
        !string.IsNullOrWhiteSpace(path) && !RootedPath.Is(path) && !path.StartsWith('-')
        && !path.Contains('\\') && !path.Split('/').Any(IsUnsafeName)
        && !path.EnumerateRunes().Any(IsHidden);

    public sealed record PortableInputs(string ToolRevision, string Criteria, string Links, string SharedChecks);

    private sealed record PortableFile(
        int SchemaVersion, string ApprovedRevision, string ToolRevision, IReadOnlyList<string> AllowedPaths,
        IReadOnlyList<string> ProtectedPaths, string Criteria, string Links, string SharedChecks);

    public IReadOnlyList<string> AllowedPaths { get; }

    /// <summary>
    /// The approved revision alone, so that a host can check the judge before it reads the protected paths from it.
    /// </summary>
    /// <exception cref="InvalidInputException">The approval is malformed.</exception>
    public static string ReadApprovedRevision(string approvalJson) => ReadApproval(approvalJson).ApprovedRevision;

    /// <summary>For a repository without a list of protected paths. <see cref="ApprovedChecks"/> closes the suite.</summary>
    /// <exception cref="InvalidInputException">The approval is malformed.</exception>
    public static AgentScope Parse(string approvalJson) => new(ReadApproval(approvalJson));

    /// <exception cref="InvalidInputException">A file is malformed, or the approval opens a protected path.</exception>
    public static AgentScope Parse(string approvalJson, string protectedPathsJson)
    {
        var scope = Parse(approvalJson);
        scope.RequireProtectedList(protectedPathsJson);
        return scope;
    }

    public void RequireProtectedList(string protectedPathsJson)
    {
        var list = StrictJson.DeserializeVersioned<ProtectedPathsFile>(
            protectedPathsJson, "protected paths", SupportedSchemaVersion);

        RequireProtected(list.ProtectedPaths);
    }

    private void RequireProtected(IReadOnlyList<string> paths)
    {
        RequireFolders(paths, "protected paths");
        foreach (var allowed in AllowedPaths)
        {
            // Ignoring case, because on some systems both names are the same folder.
            var clash = paths.FirstOrDefault(path =>
                path.StartsWith(allowed, StringComparison.OrdinalIgnoreCase)
                || allowed.StartsWith(path, StringComparison.OrdinalIgnoreCase));
            if (clash is not null)
            {
                throw new InvalidInputException($"approval: '{allowed}' would open the protected path '{clash}'.");
            }
        }
    }

    /// <summary>A full SHA-1 in lowercase, so a name or an option can never reach Git as a revision.</summary>
    public static bool IsRevision(string text) => Revision().IsMatch(text);

    /// <summary>One reason for each change that needs a person, sorted by path. Empty when there is none.</summary>
    public IReadOnlyList<string> FindProblems(IEnumerable<TreeChange> changes) =>
    [
        .. changes
            .Where(change => !IsAllowed(change))
            .OrderBy(change => change.Path, PrintedPath.ByBytes)
            .Select(change => $"{Reasons.ChecksChanged}:{PrintedPath.Of(change.Path)}"),
    ];

    /// <summary>Whether the agent may change what is at this path. Ignoring case, as some systems do.</summary>
    /// <param name="path">Relative to the repository, with forward slashes.</param>
    public bool Opens(string path) =>
        AllowedPaths.Any(allowed => path.StartsWith(allowed, StringComparison.OrdinalIgnoreCase));

    /// <exception cref="InvalidInputException">The approval is malformed.</exception>
    internal static ApprovalFile ReadApproval(string json)
    {
        var approval = StrictJson.DeserializeVersioned<ApprovalFile>(json, "approval", SupportedSchemaVersion);
        if (!IsRevision(approval.ApprovedRevision))
        {
            throw new InvalidInputException("approval: approvedRevision must be a full commit SHA in lowercase.");
        }

        RequireFolders(approval.AllowedPaths, "approval");
        return approval;
    }

    /// <summary>Whether a person already approved that the agent makes this change.</summary>
    internal bool IsAllowed(TreeChange change) =>
        ReadOrdinaryPath(change) is { } path
        && AllowedPaths.Any(allowed => path.StartsWith(allowed, StringComparison.Ordinal))
        && (path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".sql", StringComparison.Ordinal));

    /// <summary>
    /// The path of an ordinary file, before and after, that no system and no build reads in another way. Null for any other.
    /// </summary>
    internal static string? ReadOrdinaryPath(TreeChange change)
    {
        string path;
        try
        {
            path = StrictUtf8.GetString(change.Path);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }

        return change.OldMode is TreeChange.AbsentMode or TreeChange.RegularFileMode
            && change.NewMode is TreeChange.AbsentMode or TreeChange.RegularFileMode
            && !path.Split('/').Any(IsUnsafeName)
            && !path.Split('/')[..^1].Any(IsBuildFolder)
            && !path.EnumerateRunes().Any(PrintedPath.NeedsEscape)
                ? path
                : null;
    }

    // Git refuses these names too, but its own settings can turn that off.
    internal static bool IsUnsafeName(string name) =>
        name is "" or "." or ".." || name.Equals(".git", StringComparison.OrdinalIgnoreCase);

    private static bool IsBuildFolder(string name) =>
        name.Equals("bin", StringComparison.OrdinalIgnoreCase) || name.Equals("obj", StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether it can break a line, or change how a text looks without being seen.</summary>
    internal static bool IsHidden(Rune rune) => Rune.GetUnicodeCategory(rune)
        is UnicodeCategory.Control or UnicodeCategory.Format
        or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;

    /// <exception cref="InvalidInputException">There is no path, or one is not a plain folder of the repository.</exception>
    internal static void RequireFolders(IReadOnlyList<string> paths, string source)
    {
        if (paths.Count == 0)
        {
            throw new InvalidInputException($"{source}: at least one path is required.");
        }

        foreach (var path in paths)
        {
            if (path is null || !Folders().IsMatch(path) || HasRefusedName(path[..^1].Split('/')))
            {
                throw new InvalidInputException(
                    $"{source}: '{path}' must be plain folder names, each followed by '/', such as 'samples/Api/'.");
            }
        }
    }

    private static bool HasRefusedName(string[] names) =>
        names[0].Equals("artifacts", StringComparison.OrdinalIgnoreCase)
        || names.Any(name => IsUnsafeName(name) || IsBuildFolder(name));

    [GeneratedRegex(@"\A[0-9a-f]{40}\z")]
    private static partial Regex Revision();

    [GeneratedRegex(@"\A(?:[A-Za-z0-9._-]+/)+\z")]
    private static partial Regex Folders();

    internal sealed record ApprovalFile(int SchemaVersion, string ApprovedRevision, IReadOnlyList<string> AllowedPaths);

    private sealed record ProtectedPathsFile(int SchemaVersion, IReadOnlyList<string> ProtectedPaths);
}
