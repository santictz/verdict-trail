using System.Text.Json;

namespace VerdictTrail.Core;

public sealed record Fault(string File, int Line, int Start, int End, string Original, string Replacement,
    string Place, string[] Runs, string[] Notices);
public sealed record Strength(string Criterion, string Result, int Runs, int Notices);
public sealed record Measurement(Strength[] Criteria, Fault[] Faults, string[] Files)
{
    public static Measurement Read(string json, Dictionary<string, string[]> methods, bool nunit = false,
        IReadOnlySet<string>? excluded = null)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (Text(root, "schemaVersion") != "2") throw Invalid("schemaVersion");
            var tests = new Dictionary<string, string>();
            foreach (var file in root.GetProperty("testFiles").EnumerateObject())
            foreach (var test in file.Value.GetProperty("tests").EnumerateArray())
            {
                var id = Text(test, "id");
                if (!tests.TryAdd(id, Text(test, "name"))) throw Invalid($"duplicate test {id}");
            }

            var owners = new Dictionary<string, HashSet<string>>();
            foreach (var (criterion, names) in methods)
            {
                var ids = owners[criterion] = [];
                foreach (var method in names)
                {
                    var matches = tests.Where(t => Matches(t.Key, t.Value, method, nunit)).Select(t => t.Key).ToArray();
                    if (matches.Length == 0) throw Invalid($"missing method {method}");
                    ids.UnionWith(matches);
                }
            }

            var faults = new List<Fault>();
            var files = new List<string>();
            foreach (var file in root.GetProperty("files").EnumerateObject())
            {
                files.Add(file.Name);
                var source = Text(file.Value, "source");
                var mutations = file.Value.GetProperty("mutants").EnumerateArray()
                    .Select(m => new Mutation(m, source)).ToArray();
                foreach (var mutation in mutations)
                    faults.Add(mutation.Classify(file.Name, source, mutations, tests, owners, excluded));
            }

            var scored = faults.Where(f => f.Place is "Noticed" or "Unnoticed").ToArray();
            if (scored.Length == 0 && !faults.Any(f => f.Place == "Out of time"))
                throw Invalid("no measurable faults");
            return new(Assess(methods.Keys, scored), [.. faults], [.. files]);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw Invalid(ex.Message);
        }
    }

    private static Strength[] Assess(IEnumerable<string> criteria, Fault[] faults)
    {
        var active = faults.SelectMany(f => f.Notices).ToHashSet();
        return criteria.Select(id =>
        {
            var runs = faults.Where(f => f.Runs.Contains(id)).ToArray();
            var noticed = runs.Where(f => f.Notices.Contains(id)).ToArray();
            bool Shared(Fault f)
            {
                var peers = f.Runs.Where(c => c != id && active.Contains(c)).ToArray();
                return peers.Length >= 2 && peers.All(f.Notices.Contains);
            }
            var result = runs.Length == 0 ? "not measured" : noticed.Length == 0 ? "WEAK"
                : runs.Any(f => f.Notices.Length > 0 && !f.Notices.Contains(id)) && noticed.All(Shared) ? "REVIEW" : "ok";
            return new Strength(id, result, runs.Length, noticed.Length);
        }).ToArray();
    }

    private static bool Matches(string id, string name, string method, bool nunit)
    {
        var dot = method.LastIndexOf('.');
        if (nunit && dot >= 0)
            return id.StartsWith(method[..(dot + 1)], StringComparison.Ordinal)
                && name.EndsWith(method[dot..], StringComparison.Ordinal);
        return name == method || name.StartsWith(method + "(", StringComparison.Ordinal)
            || name.StartsWith(method + " (", StringComparison.Ordinal) || name.StartsWith(method + "<", StringComparison.Ordinal);
    }

    private static InvalidInputException Invalid(string reason) => new($"Invalid Stryker report: {reason}.");
    private static string Text(JsonElement item, string name) => item.GetProperty(name).GetString() ?? throw Invalid(name);

    private sealed class Mutation(JsonElement value, string source)
    {
        private readonly string _status = Text(value, "status");
        private readonly int _start = Offset(value, source, "start");
        private readonly int _end = Offset(value, source, "end");

        private static int Offset(JsonElement value, string source, string key)
        {
            var point = value.GetProperty("location").GetProperty(key);
            var line = point.GetProperty("line").GetInt32();
            var column = point.GetProperty("column").GetInt32();
            if (line < 1 || column < 1) throw Invalid(key);
            var start = 0;
            for (var i = 1; i < line; i++)
            {
                start = source.IndexOf('\n', start) + 1;
                if (start == 0) throw Invalid(key);
            }
            var end = source.IndexOfAny(['\r','\n'], start);
            if (column - 1 > (end < 0 ? source.Length : end) - start) throw Invalid(key);
            return start + column - 1;
        }

        public Fault Classify(string file, string text, Mutation[] mutations, Dictionary<string,string> tests,
            Dictionary<string,HashSet<string>> owners, IReadOnlySet<string>? excluded)
        {
            if (_start >= _end) throw Invalid("location");
            var line = value.GetProperty("location").GetProperty("start").GetProperty("line").GetInt32();
            var replacement = Text(value, "replacement");
            var isStatic = value.GetProperty("static").GetBoolean();
            var tried = _status is "Killed" or "Survived" or "Timeout";
            if (excluded != null && isStatic && tried) throw Invalid("static fault still present");
            if (!tried && _status is not ("Ignored" or "NoCoverage" or "CompileError")) throw Invalid(_status);
            string[] ReadIds(string key)
            {
                if (!value.TryGetProperty(key, out var array) || array.ValueKind == JsonValueKind.Null) return [];
                return array.EnumerateArray().Select(id => id.GetString() is string s && tests.ContainsKey(s)
                    ? s : throw Invalid(key)).ToArray();
            }

            var usesTests = tried || _status == "NoCoverage";
            string[] covered = usesTests ? ReadIds("coveredBy") : [];
            string[] killed = usesTests ? ReadIds("killedBy") : [];
            if (!isStatic && (tried && covered.Length == 0 || _status == "Killed" && killed.Length == 0
                || _status == "Survived" && killed.Length != 0 || _status == "NoCoverage" && (covered.Length + killed.Length != 0)))
                throw Invalid(_status);
            string[] Criteria(IEnumerable<string> ids) => owners.Where(o => o.Value.Overlaps(ids)).Select(o => o.Key).ToArray();
            string[] runs = tried ? Criteria(covered.Concat(killed)) : [];
            string[] notices = tried ? Criteria(killed) : [];
            var place = _status switch
            {
                "Ignored" => Ignored(),
                "CompileError" => "Not counted",
                "NoCoverage" => "Not run",
                _ when isStatic => "Not measured",
                _ when runs.Length == 0 => "Not run",
                "Timeout" when killed.Length == 0 => "Out of time",
                _ => notices.Length > 0 ? "Noticed" : "Unnoticed"
            };
            return new(file, line, _start, _end, text[_start.._end], replacement, place, runs, notices);

            string Ignored()
            {
                var mutator = Text(value, "mutatorName");
                return Text(value, "statusReason") switch
                {
                    "Removed by mutate filter" when excluded?.Contains($"{file}:{_start}:{_end}") == true => "Not measured",
                    "Removed by mutation type filter" when mutator == "String mutation" => "Not counted",
                    "Removed by block already covered filter" when mutator == "Block removal mutation" && replacement == "{}"
                        && mutations.Any(m => m._status != "Ignored" && m._start >= _start && m._end <= _end) => "Not counted",
                    _ => "Excluded by the code"
                };
            }
        }
    }
}
