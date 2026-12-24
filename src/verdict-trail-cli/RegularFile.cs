namespace VerdictTrail.Cli;

/// <summary>Files in places where the agent's code could have left something else.</summary>
internal static class RegularFile
{
    public static Task<byte[]> ReadAsync(string path, string name, long maxBytes, TimeSpan timeout) =>
        throw new NotImplementedException();
}
