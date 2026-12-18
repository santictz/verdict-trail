using System.Security.Cryptography;

namespace VerdictTrail.Workspace;

/// <summary>A file read once, so the hash always describes the content that was evaluated.</summary>
public sealed record SourceFile(string RelativePath, byte[] Content)
{
    public string Sha256 { get; } = Convert.ToHexStringLower(SHA256.HashData(Content));

    public string Text
    {
        get
        {
            using var reader = new StreamReader(new MemoryStream(Content));
            return reader.ReadToEnd();
        }
    }
}
