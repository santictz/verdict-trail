using System.Diagnostics;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

public sealed class TestFilesTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("verdict-trail-test-files-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    // The tests run at the same time, so one can start a process while another writes its program. Without care, about
    // one start in forty fails with "Text file busy".
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AProgramStartsWhileOtherTestsStartProcesses(bool isCopied)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The program is a shell script.");
        const string Script = "#!/bin/sh\nexit 7\n";
        var original = TestFiles.WriteProgram(Path.Combine(_root, "original"), Script);
        using var done = new CancellationTokenSource();
        var others = Enumerable.Range(0, 3).Select(_ => Task.Factory.StartNew(
            () =>
            {
                while (!done.IsCancellationRequested)
                {
                    using var other = Process.Start("/bin/sh", ["-c", ":"]);
                    other.WaitForExit();
                }
            },
            TestContext.Current.CancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();
        try
        {
            for (var number = 0; number < 300; number++)
            {
                var program = Path.Combine(_root, $"program-{number}");
                if (isCopied) TestFiles.Copy(original, program); else TestFiles.WriteProgram(program, Script);

                var result = await ChildProcess.RunAsync(program, [], _root, TimeSpan.FromSeconds(30));

                Assert.Equal(7, result.ExitCode);
            }
        }
        finally
        {
            await done.CancelAsync();
            await Task.WhenAll(others);
        }
    }

    [Fact]
    public void ACopyReplacesAFileOnlyWhenAsked()
    {
        var source = Path.Combine(_root, "source");
        var target = Path.Combine(_root, "target");
        File.WriteAllText(source, "new");
        File.WriteAllText(target, "old");

        Assert.ThrowsAny<Exception>(() => TestFiles.Copy(source, target));
        Assert.Equal("old", File.ReadAllText(target));
        TestFiles.Copy(source, target, overwrite: true);
        Assert.Equal("new", File.ReadAllText(target));
    }

    // These are the ways to give a file the permission to run without another process.
    [Fact]
    public void NoOtherTestCreatesAFileThatCanBeRun()
    {
        string[] calls = ["File.Copy(", ".CopyTo(Path", "File.SetUnixFileMode(", "UnixCreateMode"];
        var folder = Path.GetDirectoryName(ThisFile())!;
        var found =
            from file in Directory.GetFiles(folder, "*.cs")
            where Path.GetFileName(file) is not ("TestFiles.cs" or "TestFilesTests.cs")
            from line in File.ReadLines(file)
            where calls.Any(line.Contains)
            select $"{Path.GetFileName(file)}: {line.Trim()}";

        Assert.Empty(found);
    }

    private static string ThisFile([System.Runtime.CompilerServices.CallerFilePath] string path = "") => path;
}
