using VerdictTrail.Core;

namespace VerdictTrail.Web.Runs;

/// <summary>Order and wording of the reasons on screen. It changes no decision and no code.</summary>
public static class RunCauses
{
    /// <returns>Every reason, with the one that explains the most first. Equal ranks keep their order.</returns>
    public static IReadOnlyList<RunCause> For(Decision decision) => throw new NotImplementedException();

    /// <returns>Distinct causes, by rank and then by code.</returns>
    public static IReadOnlyList<RunCause> Options(IEnumerable<string> codes) => throw new NotImplementedException();
}
