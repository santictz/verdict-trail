using System.Text;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>Says what changed while a suite ran, which leaves the run without evidence.</summary>
internal static class CodeChange
{
    private const int MaxPaths = 3;
    private const string Message = "The code changed during the run, so the results cannot be tied to it.";

    /// <param name="more">Paths that changed in something that the state does not have, such as a permission, as bytes.</param>
    public static ToolException Between(CodeState before, CodeState after, IEnumerable<byte[]>? more = null)
    {
        byte[][] paths = [.. before.PathsChangedIn(after).Select(Encoding.UTF8.GetBytes), .. more ?? []];
        if (paths.Length > 0) return Of(paths);
        return Because(before.Commit != after.Commit
            ? $"{Message} The commit is another one."
            : $"{Message} The files are the same, but 'git status' is not.");
    }

    public static ToolException Of(IEnumerable<string> paths) => Of([.. paths.Select(Encoding.UTF8.GetBytes)]);

    public static ToolException Of(params byte[][] paths)
    {
        string[] names = [.. paths.OrderBy(path => path, PrintedPath.ByBytes).Select(path => PrintedPath.Of(path)).Distinct()];
        var total = names.Length > MaxPaths ? $" ({names.Length} in total)" : "";
        var hint = names.Any(IsBuildOutput)
            ? $" If the build writes there, add these lines to .gitignore: '{RunsFolder.BuildLines[0]}' and '{RunsFolder.BuildLines[1]}'."
            : "";
        return Because($"{Message} Changed: {string.Join(", ", names.Take(MaxPaths).Select(Quoted))}{total}.{hint}");
    }

    // The quotation mark ends the name. PrintedPath escapes the backslash, so the text of this escape is no other name.
    private static string Quoted(string name) => $"'{name.Replace("'", @"\u0027", StringComparison.Ordinal)}'";

    private static ToolException Because(string message) => new(message, failure: ToolFailure.CodeChanged);

    private static bool IsBuildOutput(string path) => path.Split('/')[..^1].Any(folder => folder is "bin" or "obj");
}
