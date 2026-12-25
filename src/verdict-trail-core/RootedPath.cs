using System.Text.RegularExpressions;

namespace VerdictTrail.Core;

/// <summary>The one rule for paths that do not start in the folder they belong to, on any system.</summary>
internal static partial class RootedPath
{
    public static bool Is(string path) => path is ['/' or '\\', ..] || Drive().IsMatch(path);

    [GeneratedRegex(@"\A[A-Za-z]:")]
    private static partial Regex Drive();
}
