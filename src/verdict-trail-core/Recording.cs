using System.Globalization;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace VerdictTrail.Core;

public enum NoteAuthor
{
    Person,
    Agent,
    Reviewer,
}

public enum AttemptStarter
{
    [JsonStringEnumMemberName("command")]
    Command,

    [JsonStringEnumMemberName("stop-hook")]
    StopHook,
}

/// <param name="Path">Relative to the recording, with forward slashes.</param>
public sealed record RecordedFile(string Path, string Sha256);

/// <summary>What prevented the agent from writing in each place, and the reviewer from doing more than reading.</summary>
public sealed record RecordedProtections(string Judge, string Approval, string Attempts, string HookSettings, string Reviewer);

/// <param name="Source">The file that has what happened. The result of the event is there, never here.</param>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(NoteEvent), "note")]
[JsonDerivedType(typeof(VerifyEvent), "verify")]
[JsonDerivedType(typeof(AttemptEvent), "attempt")]
[JsonDerivedType(typeof(ReviewEvent), "review")]
[JsonDerivedType(typeof(CheckEvent), "check")]
public abstract record RecordedEvent(string Source)
{
    /// <summary>Whether a person caused it on purpose, after the session.</summary>
    [JsonIgnore]
    public bool IsDemonstration => Source.StartsWith("demonstrations/", StringComparison.Ordinal);
}

public sealed record NoteEvent(string Source, NoteAuthor By, string Title) : RecordedEvent(Source);

public sealed record VerifyEvent(string Source) : RecordedEvent(Source);

public sealed record AttemptEvent(string Source, AttemptStarter StartedBy) : RecordedEvent(Source);

public sealed record ReviewEvent(string Source) : RecordedEvent(Source);

/// <param name="Output">What the command printed. It is the only one that leaves no other trace.</param>
public sealed record CheckEvent(string Source, int ExitCode, string Output) : RecordedEvent(Source);

/// <summary>The list of what a recording has. See specs/agent-workflow/recorded-session.md.</summary>
public sealed partial record Recording(
    int SchemaVersion,
    string Title,
    string RecordedOn,
    string Implementer,
    string Reviewer,
    IReadOnlyList<string> OtherSessions,
    RecordedProtections Protections,
    IReadOnlyList<string> LeftOut,
    IReadOnlyList<RecordedEvent> Events,
    IReadOnlyList<RecordedFile> Files)
{
    public const string FileName = "recording.json";

    private const int CurrentSchemaVersion = 1;

    /// <exception cref="InvalidInputException">This version cannot read it. The message never repeats its content.</exception>
    public static Recording Parse(ReadOnlySpan<byte> json)
    {
        Recording recording;
        try
        {
            recording = StrictJson.DeserializeVersioned<Recording>(
                ReviewAnswer.Decode(json, FileName), FileName, CurrentSchemaVersion);
        }
        catch (InvalidInputException exception)
        {
            // Its own message can repeat a name or a value of the file.
            throw new InvalidInputException(
                $"{FileName}: it is not UTF-8 JSON with the fields of schemaVersion {CurrentSchemaVersion}.", exception);
        }

        recording.Validate();
        return recording;
    }

    private void Validate()
    {
        RequireText(Title, "title");
        RequireText(Implementer, "implementer");
        RequireText(Reviewer, "reviewer");
        Require(
            DateOnly.TryParseExact(RecordedOn, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
            "recordedOn is not a date such as 2030-01-31");
        foreach (var text in OtherSessions) RequireText(text, "otherSessions");
        RequireText(Protections.Judge, "protections.judge");
        RequireText(Protections.Approval, "protections.approval");
        RequireText(Protections.Attempts, "protections.attempts");
        RequireText(Protections.HookSettings, "protections.hookSettings");
        RequireText(Protections.Reviewer, "protections.reviewer");
        Require(LeftOut.Count > 0, "leftOut is empty");
        foreach (var text in LeftOut) RequireText(text, "leftOut");

        var listed = new HashSet<string>();
        foreach (var (index, file) in Files.Index())
        {
            var name = $"file {index + 1}";
            Require(file is not null && IsPath(file.Path), $"{name} has no valid path");
            Require(file!.Path != FileName, $"{name} is the list itself");
            Require(AttemptRecord.IsSha256(file.Sha256), $"{name} has no SHA-256");
            Require(listed.Add(file.Path), $"{name} is repeated");
        }

        Require(Events.Count > 0, "events is empty");
        foreach (var (index, item) in Events.Index())
        {
            Require(item is not null, $"event {index + 1} is empty");
            ValidateEvent(item!, $"event {index + 1}", listed);
        }
    }

    private static void ValidateEvent(RecordedEvent item, string name, HashSet<string> listed)
    {
        Require(listed.Contains(item.Source), $"the source of {name} is not listed");
        var isInItsPlace = item switch
        {
            NoteEvent => IsNote(item.Source),
            VerifyEvent or CheckEvent => EvidencePath().IsMatch(item.Source),
            AttemptEvent => AttemptPath().IsMatch(item.Source),
            _ => ReviewPath().IsMatch(item.Source),
        };
        Require(isInItsPlace, $"the source of {name} is not where its kind asks");
        if (item is NoteEvent note)
        {
            RequireText(note.Title, $"the title of {name}");
        }
        else if (item is CheckEvent check)
        {
            Require(check.ExitCode is 0 or 1, $"the exit code of {name} is not 0 or 1");
            Require(listed.Contains(check.Output) && IsNote(check.Output), $"the output of {name} is not a listed file in notes/");
        }
    }

    private static bool IsNote(string path) => path.StartsWith("notes/", StringComparison.Ordinal);

    private static bool IsText(string? text) =>
        !string.IsNullOrWhiteSpace(text) && text.All(character => character is >= ' ' and <= '~');

    // Not a drive either, which is a complete path on Windows.
    private static bool IsPath(string? path) =>
        IsText(path) && !path!.Contains('\\') && !Drive().IsMatch(path) && !path.Split('/').Any(name => name is "" or "." or "..");

    private static void RequireText(string? text, string name) => Require(IsText(text), $"{name} is not one line of printable ASCII");

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidInputException($"{FileName}: {problem}.");
        }
    }

    private const string Id = "[0-9]{8}T[0-9]{6}Z-[0-9a-f]{8}";

    [GeneratedRegex(@"\A[A-Za-z]:")]
    private static partial Regex Drive();

    [GeneratedRegex($@"\A(?:before|demonstrations/[^/]+)/artifacts/runs/{Id}/evidence\.json\z")]
    private static partial Regex EvidencePath();

    [GeneratedRegex($@"\A(?:demonstrations/[^/]+/)?attempts/{Id}/attempt\.json\z")]
    private static partial Regex AttemptPath();

    [GeneratedRegex($@"\Aattempts/{Id}/review\.json\z")]
    private static partial Regex ReviewPath();
}
