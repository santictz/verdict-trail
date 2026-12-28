using System.Text;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>
/// The files that one run needs and no other, in a folder of the temporary one that only this user can open. Disposing
/// deletes it.
/// </summary>
internal sealed class SuiteCopy : IDisposable
{
    private readonly string _folder = RealPath.Of(Directory.CreateTempSubdirectory("verdict-trail-verify-").FullName);

    private SuiteCopy()
    {
        Directory.CreateDirectory(Code);
        Directory.CreateDirectory(Results);
    }

    public string Code => Path.Combine(_folder, "code");

    /// <summary>Where the suite leaves its report. Apart from the code, which is all from the repository.</summary>
    public string Results => Path.Combine(_folder, "results");

    /// <summary>Everything that Git shows on disk.</summary>
    public static Task<SuiteCopy> OfDiskAsync(FilesOnDisk disk) => Fill(copy =>
    {
        // A link goes after the files, so that no file is ever written through one.
        foreach (var file in disk.Files.Values.Where(file => file.Name is not null).OrderBy(file => file.IsLink))
        {
            disk.CopyTo(copy.Code, file);
        }

        return Task.CompletedTask;
    });

    /// <summary>The approved checks, with the code that is on disk.</summary>
    public static Task<SuiteCopy> OfApprovedAsync(ApprovedRevision approved, FilesOnDisk disk, ApprovedChecks checks) => Fill(async copy =>
    {
        var files = approved.Files.Keys.Union(disk.Files.Keys)
            .Select(key => (Before: approved.Files.GetValueOrDefault(key), After: disk.Files.GetValueOrDefault(key)))
            .OrderBy(file => (file.Before ?? file.After)!.IsLink);
        foreach (var (before, after) in files)
        {
            // Not a converted one, so the approved tests always have the approved bytes.
            var isSame = before is not null && after is not null && after.IsSameAs(before);
            if (isSame || checks.IsCode(ApprovedRevision.ChangeOf(before, after)))
            {
                if (after is not null) disk.CopyTo(copy.Code, after);
            }
            else if (before is { Name: not null })
            {
                copy.Write(before, await approved.ReadAsync(before));
            }
        }
    });

    /// <summary>Copies one result to the folder of the run, if the suite left it.</summary>
    public void Keep(string name, string folder)
    {
        var file = new FileInfo(Path.Combine(Results, name));
        if (file.LinkTarget is not null)
        {
            throw new ToolException($"The suite left a link in the place of '{name}'.");
        }

        if (file.Exists)
        {
            file.CopyTo(Path.Combine(folder, name));
        }
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ToolException($"The copy '{_folder}' could not be deleted: {exception.Message}", exception);
        }
    }

    private static async Task<SuiteCopy> Fill(Func<SuiteCopy, Task> fill)
    {
        var copy = new SuiteCopy();
        try
        {
            await fill(copy);
            return copy;
        }
        catch
        {
            copy.Dispose();
            throw;
        }
    }

    private void Write(ComparedFile file, byte[] content)
    {
        var target = Path.Combine(Code, file.Name!);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        if (file.IsLink)
        {
            File.CreateSymbolicLink(target, ApprovedRevision.TargetOf(file, content));
            return;
        }

        // Where two names are the same file, the second one fails instead of replacing the first.
        using (var stream = new FileStream(target, FileMode.CreateNew, FileAccess.Write))
        {
            stream.Write(content);
        }

        FilesOnDisk.SetMode(target, file.Mode);
    }
}
