namespace SpecProof.Cli.Tests;

/// <summary>A throwaway folder that looks like a repository and holds the specs and fixtures.</summary>
public sealed class TemporaryRepository : IDisposable
{
    public TemporaryRepository()
    {
        Directory.CreateDirectory(Path.Combine(Root, ".git"));
        foreach (var folder in new[] { "specs", "fixtures" })
        {
            var source = Path.Combine(AppContext.BaseDirectory, folder);
            foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                Write(Path.GetRelativePath(AppContext.BaseDirectory, file), File.ReadAllText(file));
            }
        }
    }

    public string Root { get; } = Path.Combine(Path.GetTempPath(), $"specproof-cli-{Guid.NewGuid():N}");

    public void Write(string relativePath, string content)
    {
        var path = Path.Combine(Root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);
}
