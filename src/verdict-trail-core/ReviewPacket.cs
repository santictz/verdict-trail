namespace VerdictTrail.Core;

public enum LineChange
{
    Same,
    Removed,
    Added,
}

/// <param name="Text">With its line feed. Only the last line of a file can lack it.</param>
public sealed record ChangedLine(LineChange Change, byte[] Text);

/// <summary>One file that differs between the approved revision and the candidate, with its complete text.</summary>
public sealed class ChangedFile
{
    private ChangedFile(byte[] path, string kind, IReadOnlyList<ChangedLine> lines)
    {
        Path = path;
        Kind = kind;
        Lines = lines;
    }

    public byte[] Path { get; }

    public string Kind { get; }

    public IReadOnlyList<ChangedLine> Lines { get; }

    /// <param name="before">Null when the file is new.</param>
    /// <param name="after">Null when the file is deleted.</param>
    /// <param name="lines">Every line of both. Only read when the file has both.</param>
    /// <exception cref="InvalidInputException">The lines are not exactly those of the two files.</exception>
    public static ChangedFile Create(byte[] path, byte[]? before, byte[]? after, IReadOnlyList<ChangedLine> lines) =>
        throw new NotImplementedException();
}

/// <summary>A file of the judge that the reviewer needs complete.</summary>
public sealed record PacketFile(string Path, byte[] Content);

/// <summary>
/// The only thing that a reviewer reads. What comes from a file is quoted, so that it cannot look like the words of this
/// tool, and nothing in it is invisible. See specs/agent-workflow/reviews.md.
/// </summary>
public static class ReviewPacket
{
    /// <param name="rules">REVIEW.md, the criteria and the links, in that order.</param>
    public static byte[] Write(
        AttemptRecord attempt, IReadOnlyList<PacketFile> rules, IReadOnlyList<ChangedFile> changes, byte[] evidence) =>
        throw new NotImplementedException();
}
