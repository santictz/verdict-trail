using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace VerdictTrail.Core;

/// <summary>One path that differs between two trees, as Git reports it. A mode of 000000 means that it does not exist.</summary>
/// <param name="Path">The bytes that Git gave, because decoding them could make two paths equal.</param>
public sealed record TreeChange(string OldMode, string NewMode, byte[] Path);

/// <summary>What a person approved: a revision, and the only folders where an agent may change code.</summary>
public sealed partial class AgentScope
{
    private const int SupportedSchemaVersion = 1;
    private const string AbsentMode = "000000";
    private const string RegularFileMode = "100644";

    internal static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private AgentScope(ApprovalFile approval)
    {
        ApprovedRevision = approval.ApprovedRevision;
        AllowedPaths = approval.AllowedPaths;
    }

    public string ApprovedRevision { get; }

    public IReadOnlyList<string> AllowedPaths { get; }

    /// <summary>
    /// The approved revision alone, so that a host can check the judge before it reads the protected paths from it.
    /// </summary>
    /// <exception cref="InvalidInputException">The approval is malformed.</exception>
    public static string ReadApprovedRevision(string approvalJson) => ReadApproval(approvalJson).ApprovedRevision;

    /// <exception cref="InvalidInputException">A file is malformed, or the approval opens a protected path.</exception>
    public static AgentScope Parse(string approvalJson, string protectedPathsJson)
    {
        var approval = ReadApproval(approvalJson);
        var list = StrictJson.DeserializeVersioned<ProtectedPathsFile>(
            protectedPathsJson, "protected paths", SupportedSchemaVersion);

        RequireFolders(list.ProtectedPaths, "protected paths");
        foreach (var allowed in approval.AllowedPaths)
        {
            // Ignoring case, because on some systems both names are the same folder.
            var clash = list.ProtectedPaths.FirstOrDefault(path =>
                path.StartsWith(allowed, StringComparison.OrdinalIgnoreCase)
                || allowed.StartsWith(path, StringComparison.OrdinalIgnoreCase));
            if (clash is not null)
            {
                throw new InvalidInputException($"approval: '{allowed}' would open the protected path '{clash}'.");
            }
        }

        return new AgentScope(approval);
    }

    /// <summary>A full SHA-1 in lowercase, so a name or an option can never reach Git as a revision.</summary>
    public static bool IsRevision(string text) => Revision().IsMatch(text);

    /// <summary>One reason for each change that needs a person, sorted by path. Empty when there is none.</summary>
    public IReadOnlyList<string> FindProblems(IEnumerable<TreeChange> changes) =>
    [
        .. changes
            .Where(change => !IsAllowed(change))
            .OrderBy(change => change.Path, Comparer<byte[]>.Create((left, right) => left.AsSpan().SequenceCompareTo(right)))
            .Select(change => $"{Reasons.ChecksChanged}:{ToPrintable(change.Path)}"),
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

    private bool IsAllowed(TreeChange change)
    {
        string path;
        try
        {
            path = StrictUtf8.GetString(change.Path);
        }
        catch (DecoderFallbackException)
        {
            return false;
        }

        return change.OldMode is AbsentMode or RegularFileMode
            && change.NewMode is AbsentMode or RegularFileMode
            && AllowedPaths.Any(allowed => path.StartsWith(allowed, StringComparison.Ordinal))
            && (path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".sql", StringComparison.Ordinal))
            && !path.Split('/').Any(IsUnsafeName)
            && !path.Split('/')[..^1].Any(IsBuildFolder)
            && !path.EnumerateRunes().Any(NeedsEscape);
    }

    // Git refuses these names too, but its own settings can turn that off.
    private static bool IsUnsafeName(string name) =>
        name is "" or "." or ".." || name.Equals(".git", StringComparison.OrdinalIgnoreCase);

    private static bool IsBuildFolder(string name) =>
        name.Equals("bin", StringComparison.OrdinalIgnoreCase) || name.Equals("obj", StringComparison.OrdinalIgnoreCase);

    // Paths come from the agent. Escaped, they stay on one line and two of them never print the same text.
    private static string ToPrintable(ReadOnlySpan<byte> path)
    {
        var text = new StringBuilder();
        while (!path.IsEmpty)
        {
            var isValid = Rune.DecodeFromUtf8(path, out var rune, out var length) == System.Buffers.OperationStatus.Done;
            if (!isValid)
            {
                foreach (var value in path[..length]) text.Append(CultureInfo.InvariantCulture, $"\\x{value:x2}");
            }
            else if (rune.Value == '\\')
            {
                text.Append(@"\\");
            }
            else if (NeedsEscape(rune))
            {
                foreach (var unit in rune.ToString()) text.Append(CultureInfo.InvariantCulture, $"\\u{(int)unit:x4}");
            }
            else
            {
                text.Append(rune);
            }

            path = path[length..];
        }

        return text.ToString();
    }

    private static bool NeedsEscape(Rune rune) => rune.Value == '\\' || IsHidden(rune);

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
