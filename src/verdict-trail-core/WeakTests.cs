namespace VerdictTrail.Core;

public sealed record Fault(string File, int Line, int Start, int End, string Original, string Replacement,
    string Place, string[] Runs, string[] Notices);
public sealed record Strength(string Criterion, string Result, int Runs, int Notices);
public sealed record Measurement(Strength[] Criteria, Fault[] Faults, string[] Files)
{
    public static Measurement Read(string json, Dictionary<string, string[]> methods, bool nunit = false,
        IReadOnlySet<string>? excluded = null) => throw new NotImplementedException();
}
