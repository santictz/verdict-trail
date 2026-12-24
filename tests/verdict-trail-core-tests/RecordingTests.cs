using System.Text;
using System.Text.Json.Nodes;

namespace VerdictTrail.Core.Tests;

/// <summary>Recorded session 10 of specs/agent-workflow/recorded-session.md: what a list of a recording cannot say.</summary>
public class RecordingTests
{
    private const string Run = "artifacts/runs/20300101T000000Z-00000000/evidence.json";
    private const string Attempt = "attempts/20300101T000000Z-00000000";

    private const string Valid = $$"""
        {
          "schemaVersion": 1, "title": "Title", "recordedOn": "2030-01-31", "implementer": "Agent", "reviewer": "Reviewer",
          "otherSessions": ["Other"],
          "protections": {"judge": "a", "approval": "b", "attempts": "c", "hookSettings": "d", "reviewer": "e"},
          "leftOut": ["The conversation"],
          "events": [
            {"kind": "note", "by": "person", "title": "Task", "source": "notes/task.md"},
            {"kind": "verify", "source": "before/{{Run}}"},
            {"kind": "attempt", "source": "{{Attempt}}/attempt.json", "startedBy": "stop-hook"},
            {"kind": "review", "source": "{{Attempt}}/review.json"},
            {"kind": "check", "source": "demonstrations/a b/{{Run}}", "exitCode": 1, "output": "notes/check.txt"}
          ],
          "files": [
            {"path": "notes/task.md", "sha256": "0000000000000000000000000000000000000000000000000000000000000000"},
            {"path": "notes/check.txt", "sha256": "0000000000000000000000000000000000000000000000000000000000000000"},
            {"path": "before/{{Run}}", "sha256": "0000000000000000000000000000000000000000000000000000000000000000"},
            {"path": "demonstrations/a b/{{Run}}", "sha256": "0000000000000000000000000000000000000000000000000000000000000000"},
            {"path": "{{Attempt}}/attempt.json", "sha256": "0000000000000000000000000000000000000000000000000000000000000000"},
            {"path": "{{Attempt}}/review.json", "sha256": "0000000000000000000000000000000000000000000000000000000000000000"}
          ]
        }
        """;

    [Fact]
    public void ReadsAListWithEveryKind()
    {
        var recording = Parse(Valid);

        Assert.Equal(
            [typeof(NoteEvent), typeof(VerifyEvent), typeof(AttemptEvent), typeof(ReviewEvent), typeof(CheckEvent)],
            recording.Events.Select(item => item.GetType()));
        Assert.Equal([false, false, false, false, true], recording.Events.Select(item => item.IsDemonstration));
        Assert.Equal(AttemptStarter.StopHook, ((AttemptEvent)recording.Events[2]).StartedBy);
        Assert.Empty(Parse(Valid.Replace("[\"Other\"]", "[]")).OtherSessions);
    }

    [Fact]
    public void TheKindCanBeInAnyPlace() => Assert.IsType<VerifyEvent>(
        Parse(Valid.Replace($$"""{"kind": "verify", "source": "before/{{Run}}"}""", $$"""{"source": "before/{{Run}}", "kind": "verify"}""")).Events[1]);

    public static TheoryData<string> Texts =>
    [
        "title", "implementer", "reviewer", "otherSessions/0", "leftOut/0", "events/0/title", "events/0/source", "files/0/path",
        "protections/judge", "protections/approval", "protections/attempts", "protections/hookSettings", "protections/reviewer",
    ];

    [Theory]
    [MemberData(nameof(Texts))]
    public void EachTextIsOneVisibleLine(string field)
    {
        foreach (var value in new[] { "", " ", "a\nb", "a\rb", "a\u001b[2K", "a\u202eb", "a\u2028b", "\u00e9", "a\tb", "a\u007f" })
        {
            AssertRefused(field, JsonValue.Create(value));
        }

        AssertRefused(field, null);
        AssertRefused(field, 1);
    }

    [Theory]
    [InlineData("leftOut", "[]")]
    [InlineData("events", "[]")]
    [InlineData("events", "[null]")]
    [InlineData("files", "[]")]
    [InlineData("files", "[null]")]
    [InlineData("recordedOn", "\"2030-1-31\"")]
    [InlineData("recordedOn", "\"2030-02-30\"")]
    [InlineData("recordedOn", "\"2030-01-31T00:00:00Z\"")]
    [InlineData("schemaVersion", "2")]
    [InlineData("events/0/kind", "\"other\"")]
    [InlineData("events/0/kind", "\"verify\"")]
    [InlineData("events/0/by", "\"judge\"")]
    [InlineData("events/0/by", "0")]
    [InlineData("events/0/source", "\"notes/other.md\"")]
    [InlineData("events/0/source", "\"before/artifacts/runs/20300101T000000Z-00000000/evidence.json\"")]
    [InlineData("events/1/source", "\"notes/task.md\"")]
    [InlineData("events/1/source", "\"attempts/20300101T000000Z-00000000/attempt.json\"")]
    [InlineData("events/1/exitCode", "0")]
    [InlineData("events/2/source", "\"attempts/20300101T000000Z-00000000/review.json\"")]
    [InlineData("events/2/startedBy", "\"agent\"")]
    [InlineData("events/3/source", "\"attempts/20300101T000000Z-00000000/attempt.json\"")]
    [InlineData("events/4/source", "\"notes/task.md\"")]
    [InlineData("events/4/exitCode", "2")]
    [InlineData("events/4/exitCode", "-1")]
    [InlineData("events/4/output", "\"notes/other.txt\"")]
    [InlineData("events/4/output", "\"attempts/20300101T000000Z-00000000/attempt.json\"")]
    [InlineData("files/0/sha256", "\"\"")]
    [InlineData("files/0/sha256", "\"000000000000000000000000000000000000000000000000000000000000000G\"")]
    [InlineData("files/0/sha256", "\"ABCDEF0000000000000000000000000000000000000000000000000000000000\"")]
    [InlineData("files/0/size", "1")]
    [InlineData("extra", "1")]
    public void RefusesWhatCannotBe(string field, string value) => AssertRefused(field, JsonNode.Parse(value));

    [Theory]
    [InlineData("recording.json")]
    [InlineData("notes/check.txt")]
    [InlineData("/notes/a")]
    [InlineData("C:/notes/a")]
    [InlineData("C:a")]
    [InlineData("../a")]
    [InlineData("notes/../a")]
    [InlineData("notes/./a")]
    [InlineData("notes//a")]
    [InlineData("notes/a/")]
    [InlineData("notes\\a")]
    public void RefusesAPathThatIsNotOfOneListedFile(string path)
    {
        var recording = JsonNode.Parse(Valid)!;
        recording["files"]!.AsArray().Add(new JsonObject { ["path"] = path, ["sha256"] = new string('0', 64) });

        AssertRefused(recording.ToJsonString());
    }

    [Theory]
    [InlineData("title")]
    [InlineData("otherSessions")]
    [InlineData("protections/reviewer")]
    [InlineData("events/0/kind")]
    [InlineData("events/0/by")]
    [InlineData("events/0/title")]
    [InlineData("events/2/startedBy")]
    [InlineData("events/4/exitCode")]
    [InlineData("events/4/output")]
    [InlineData("files/0/sha256")]
    public void RefusesAMissingField(string field)
    {
        var recording = JsonNode.Parse(Valid)!;
        var (parent, name) = Find(recording, field);
        Assert.True(parent.AsObject().Remove(name));

        AssertRefused(recording.ToJsonString());
    }

    // Two kinds would let each reader choose one.
    [Fact]
    public void RefusesTwoKinds() => AssertRefused(Valid.Replace("\"kind\": \"verify\",", "\"kind\": \"verify\", \"kind\": \"verify\","));

    private static void AssertRefused(string field, JsonNode? value)
    {
        var recording = JsonNode.Parse(Valid)!;
        var (parent, name) = Find(recording, field);
        if (parent is JsonArray items) items[int.Parse(name)] = value; else parent[name] = value;
        AssertRefused(recording.ToJsonString());
    }

    private static void AssertRefused(string json) => Assert.Throws<InvalidInputException>(() => Parse(json));

    private static (JsonNode Parent, string Name) Find(JsonNode root, string field)
    {
        var names = field.Split('/');
        var parent = names[..^1].Aggregate(root, (node, name) => node is JsonArray items ? items[int.Parse(name)]! : node[name]!);
        return (parent, names[^1]);
    }

    private static Recording Parse(string json) => Recording.Parse(Encoding.UTF8.GetBytes(json));
}
