using System.Text;
using VerdictTrail.Core;

namespace VerdictTrail.Cli;

internal static class WeakSummary
{
    public static string Render(Measurement result, string prefix, string[] missing, bool mtp, bool markdown)
    {
        var text = new StringBuilder();
        var total = result.Faults.Count(f => f.Place != "Not counted");
        text.AppendLine($"  Weak tests  {total} faults in {(prefix.Length == 0 ? "." : prefix.TrimEnd('/'))}. Texts are not measured");
        foreach (var c in result.Criteria)
        {
            var shared = c.Result == "REVIEW" ? ", and only what every other active criterion running them notices" : "";
            text.AppendLine($"  {c.Criterion}  {c.Result,-12} notices {c.Notices} of {c.Runs}{shared}");
        }
        foreach (var place in new[] { "Unnoticed", "Out of time", "Excluded by the code", "Not measured" })
        {
            var items = result.Faults.Where(f => f.Place == place).ToArray();
            text.AppendLine($"  {place}: {items.Length}");
            foreach (var f in items) Describe(f);
        }
        var notRun = result.Faults.Where(f => f.Place == "Not run").ToArray();
        text.AppendLine($"  Not run by any criterion: {notRun.Length}");
        if (markdown)
            foreach (var group in notRun.GroupBy(f => f.File)) text.AppendLine($"    {group.Key}: {group.Count()}");
        text.AppendLine($"  Files not measured: {missing.Length}");
        foreach (var file in missing) text.AppendLine($"    {file}");
        if (mtp) text.AppendLine("  On Testing.Platform, code that keeps values in static fields can give a wrong result");
        if (!markdown) return text.ToString();
        foreach (var c in result.Criteria)
        {
            text.AppendLine($"  {c.Criterion} misses and another criterion notices:");
            foreach (var f in result.Faults.Where(f => f.Place == "Noticed" && f.Runs.Contains(c.Criterion) && !f.Notices.Contains(c.Criterion)))
                Describe(f);
        }
        return "# Weak tests\n\n    " + text.ToString().Replace("\n", "\n    ").TrimEnd() + "\n";

        void Describe(Fault f)
        {
            text.AppendLine($"    {f.File}:{f.Line}");
            text.AppendLine($"      {f.Original}  ->  {f.Replacement}");
            if (f.Runs.Length > 0) text.AppendLine($"      runs in {string.Join(", ", f.Runs)}");
        }
    }
}
