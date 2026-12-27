using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace VerdictTrail.Cli.Tests;

/// <summary>
/// The dashboard of the installed package, checks 12 to 14 and 20 of specs/verify/nuget-tool.md. The port is fixed, so they
/// need it free. Saving a decision needs a browser: scripts/installed-dashboard.mjs.
/// </summary>
[Collection(nameof(InstalledTool))]
public sealed class DashboardCommandTests(InstalledTool tool) : IDisposable
{
    private const string Home = "http://127.0.0.1:5188/";
    private const string Invalid = "{ this is not JSON";
    private const string Other = """
        {
          "Urls": "http://0.0.0.0:5199", "AllowedHosts": "*", "Kestrel": { "Endpoints": { "Other": { "Url": "http://0.0.0.0:5199" } } },
          "Logging": { "LogLevel": { "Default": "Trace" } }
        }
        """;

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private readonly TemporaryRepository _repository = new();
    private readonly HttpClient _client = new();
    private readonly StringBuilder _output = new();
    private readonly List<int> _seen = [];
    private readonly List<DateTime> _started = [];
    private Process? _process;

    /// <summary>Deleted after the process ends, because a copy of the dashboard runs from it.</summary>
    private TemporaryRepository? _other;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string Program => Path.Combine(tool.InstalledFolder, "verdict-trail.dll");

    public void Dispose()
    {
        if (_process is { HasExited: false }) _process.Kill(entireProcessTree: true);
        // Also those that lost their parent. One that is left would keep the port and make the next tests fail.
        foreach (var (id, started) in _seen.Zip(_started))
        {
            try
            {
                using var process = Process.GetProcessById(id);
                // The number can already be of another program.
                if (process.StartTime != started) continue;
                process.Kill();
                process.WaitForExit(Timeout);
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
            {
                // It ended before.
            }
        }

        _process?.Dispose();
        _client.Dispose();
        _repository.Dispose();
        _other?.Dispose();
    }

    // NuGet tool 12 and 13: the repository has settings and files with the names of those of the dashboard, in its root and in the
    // folder where a person is. The command gives the dashboard another folder. In a clone it starts right there.
    [Theory]
    [InlineData(Invalid, true)]
    [InlineData(Invalid, false)]
    [InlineData(Other, true)]
    [InlineData(Other, false)]
    public async Task ShowsTheRepositoryAndNotItsSettings(string settings, bool isTheCommand)
    {
        foreach (var folder in new[] { "", "inside/" })
        {
            _repository.Write($"{folder}appsettings.json", settings);
            _repository.Write($"{folder}appsettings.Production.json", settings);
            _repository.Write($"{folder}wwwroot/verdict-trail.js", "of the repository");
        }

        string[] command = isTheCommand
            ? ["verdict-trail", "dashboard"]
            : [Path.Combine(tool.InstalledFolder, "dashboard/verdict-trail-web.dll")];
        await StartAsync("inside", "dotnet", command);

        AssertItShowsTheRepository();
        Assert.DoesNotContain("of the repository", await _client.GetStringAsync($"{Home}verdict-trail.js", Token));
        var smoke = await Workspace.ChildProcess.RunAsync(
            "bash", [Path.Combine(InstalledTool.Sources, "scripts/check-dashboard.sh")], _repository.Root, Timeout);
        Assert.True(smoke.ExitCode == 0, Encoding.UTF8.GetString(smoke.Error));
        await StopAsync("TERM");
        Assert.DoesNotContain("trce:", _output.ToString());
    }

    // NuGet tool 14
    [Theory]
    [InlineData("INT", true)]
    [InlineData("INT", false)]
    [InlineData("TERM", true)]
    [InlineData("TERM", false)]
    public async Task ASignalEndsItWithoutAnError(string signal, bool isThroughTheSdk)
    {
        string[] command = isThroughTheSdk ? ["verdict-trail", "dashboard"] : [Program, "dashboard"];
        await StartAsync("", "dotnet", command);

        var exitCode = await StopAsync(signal);

        // The "dotnet" of .NET 11 dies with SIGTERM, and does not pass it on.
        if (exitCode != 143 || !isThroughTheSdk || signal != "TERM") Assert.Equal(0, exitCode);
    }

    // NuGet tool 14: the same with every SDK, whatever it does with the other signals.
    [Fact]
    public async Task ItAlsoEndsWhenTheSdkThatStartedItIsKilled()
    {
        await StartAsync("", "dotnet", "verdict-trail", "dashboard");

        await StopAsync("KILL");

        Assert.Contains("The dashboard stopped.", Output());
    }

    // NuGet tool 14: a person can leave it open and close the shell.
    [Fact]
    public async Task ItGoesOnWithoutTheShellThatStartedIt()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "It needs a shell.");
        await StartAsync("", "sh", "-c", $"dotnet '{Program}' dashboard; true");
        Assert.Equal(3, _seen.Count);

        await SignalAsync("KILL", _seen[0]);
        await Task.Delay(TimeSpan.FromSeconds(1), Token);

        using (var response = await _client.GetAsync(Home, Token)) Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await SignalAsync("TERM", _seen[1]);
        await ExitAsync();
    }

    // NuGet tool 14: nobody is there to end it.
    [Fact]
    public async Task ItAlsoEndsWhenTheCommandIsKilled()
    {
        await StartAsync("", "dotnet", Program, "dashboard");
        var dashboard = Process.GetProcessById(Assert.Single(await ChildrenAsync(_process!.Id)));

        _process.Kill();

        await dashboard.WaitForExitAsync(Token).WaitAsync(Timeout, Token);
        AssertThePortIsFree();
    }

    // NuGet tool 14
    [Theory]
    [InlineData("KILL")]
    [InlineData("TERM")]
    public async Task ADashboardThatEndsByItselfIsAnError(string signal)
    {
        await StartAsync("", "dotnet", Program, "dashboard");

        await SignalAsync(signal, Assert.Single(await ChildrenAsync(_process!.Id)));

        Assert.Equal(3, await ExitAsync());
        Assert.Contains("ended by itself", _output.ToString());
    }

    // NuGet tool 14
    [Fact]
    public async Task ATakenPortIsAnError()
    {
        using var other = new TcpListener(IPAddress.Loopback, 5188);
        other.Start();
        Start("", "dotnet", Program, "dashboard");

        Assert.Equal(3, await ExitAsync());
        Assert.Contains("5188 is already in use", _output.ToString());
        Assert.DoesNotContain("   at ", _output.ToString());
        Assert.DoesNotContain(Home, _output.ToString());
    }

    // NuGet tool 14: a copy of .NET with everything but ASP.NET Core.
    [Fact]
    public async Task WithoutTheRuntimeOfAspNetCoreItSaysSo()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "It needs symbolic links.");
        var installed = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "../../.."));
        var copy = tool.PathOf("without-aspnetcore");
        Directory.CreateDirectory(Path.Combine(copy, "shared"));
        TestFiles.Copy(Path.Combine(installed, "dotnet"), Path.Combine(copy, "dotnet"));
        Directory.CreateSymbolicLink(Path.Combine(copy, "host"), Path.Combine(installed, "host"));
        Directory.CreateSymbolicLink(
            Path.Combine(copy, "shared/Microsoft.NETCore.App"), Path.Combine(installed, "shared/Microsoft.NETCore.App"));
        Start("", Path.Combine(copy, "dotnet"), Program, "dashboard");

        Assert.Equal(3, await ExitAsync());
        Assert.Contains("needs the ASP.NET Core runtime", _output.ToString());
        Assert.DoesNotContain("in use", _output.ToString());
    }

    // NuGet tool 14
    [Theory]
    [InlineData("--port", "5000")]
    [InlineData("--help")]
    [InlineData("extra")]
    public async Task AnOptionIsAnError(params string[] options)
    {
        Start("", "dotnet", [Program, "dashboard", .. options]);

        Assert.Equal(2, await ExitAsync());
    }

    [Fact]
    public async Task OutsideARepositoryItIsAnError() =>
        Assert.Equal(3, (await tool.RunAsync(tool.Outside, "dashboard")).ExitCode);

    // NuGet tool 20
    [Fact]
    public async Task TheRepositoryAroundTheInstalledFolderIsNotTheOneShown()
    {
        var other = _other = new TemporaryRepository();
        foreach (var file in Directory.GetFiles(tool.InstalledFolder, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(other.Root, "installed", Path.GetRelativePath(tool.InstalledFolder, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            TestFiles.Copy(file, target);
        }

        await StartAsync("", "dotnet", Path.Combine(other.Root, "installed/verdict-trail.dll"), "dashboard");

        AssertItShowsTheRepository();
        Assert.Equal(0, await StopAsync("TERM"));
    }

    /// <summary>The page needs a browser to say its runs. The dashboard prints the repository that it uses.</summary>
    private void AssertItShowsTheRepository() => Assert.Contains($"Dashboard of {RealPath.Of(_repository.Root)}: {Home} ", Output());

    private void Start(string folder, string program, params string[] arguments)
    {
        if (arguments[0] == "verdict-trail" && !Directory.Exists(Path.Combine(_repository.Root, ".config"))) tool.AddManifestTo(_repository.Root);
        var startInfo = new ProcessStartInfo(program, arguments)
        {
            WorkingDirectory = Path.Combine(_repository.Root, folder), RedirectStandardOutput = true, RedirectStandardError = true,
        };
        foreach (var (name, value) in tool.Environment) startInfo.Environment[name] = value;
        _process = Process.Start(startInfo)!;
        _process.ErrorDataReceived += (_, line) => { lock (_output) _output.AppendLine(line.Data); };
        _process.OutputDataReceived += (_, line) => { lock (_output) _output.AppendLine(line.Data); };
        _process.BeginErrorReadLine();
        _process.BeginOutputReadLine();
    }

    private void See(params int[] processes)
    {
        foreach (var id in processes)
        {
            using var process = Process.GetProcessById(id);
            _started.Add(process.StartTime);
            _seen.Add(id);
        }
    }

    /// <summary>Waits for the address, and then the port has to answer at the first try.</summary>
    private async Task StartAsync(string folder, string program, params string[] arguments)
    {
        AssertThePortIsFree();
        Start(folder, program, arguments);
        for (var waited = Stopwatch.StartNew(); !Output().Contains(Home); await Task.Delay(50, Token))
        {
            Assert.True(!_process!.HasExited && waited.Elapsed < Timeout, Output());
        }

        See(_process!.Id);
        for (var i = 0; i < _seen.Count; i++) See(await ChildrenAsync(_seen[i]));
        using var response = await _client.GetAsync(Home, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private string Output()
    {
        lock (_output) return _output.ToString();
    }

    private async Task<int> StopAsync(string signal)
    {
        // A terminal sends Ctrl+C to every process. Whoever stops a service only knows the first one.
        await SignalAsync(signal, signal == "INT" ? [.. _seen] : [_seen[0]]);
        var exitCode = await ExitAsync();
        // The output closes a moment before the processes end, and the first one does not always wait for the others.
        for (var waited = Stopwatch.StartNew(); _seen.Any(IsAlive); await Task.Delay(50, Token))
        {
            Assert.True(waited.Elapsed < TimeSpan.FromSeconds(5), "A process is still alive.");
        }

        AssertThePortIsFree();
        return exitCode;
    }

    private static bool IsAlive(int id)
    {
        try
        {
            using var process = Process.GetProcessById(id);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private async Task<int> ExitAsync()
    {
        try
        {
            await _process!.WaitForExitAsync(Token).WaitAsync(Timeout, Token);
        }
        catch (TimeoutException)
        {
            var states = await Workspace.ChildProcess.RunAsync(
                "ps", ["-o", "pid,ppid,stat,args", "-p", string.Join(',', _seen)], "/", Timeout);
            Assert.Fail($"It did not end. Output: {Output()} Processes: {Encoding.UTF8.GetString(states.Output)}");
        }

        return _process.ExitCode;
    }

    private static async Task SignalAsync(string signal, params int[] processes)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has no signals.");
        var result = await Workspace.ChildProcess.RunAsync(
            "kill", [$"-{signal}", .. processes.Select(id => id.ToString(CultureInfo.InvariantCulture))], "/", Timeout);
        Assert.Equal(0, result.ExitCode);
    }

    private static async Task<int[]> ChildrenAsync(int process)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "It needs pgrep.");
        var result = await Workspace.ChildProcess.RunAsync("pgrep", ["-P", process.ToString(CultureInfo.InvariantCulture)], "/", Timeout);
        return [.. Encoding.UTF8.GetString(result.Output).Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(id => int.Parse(id, CultureInfo.InvariantCulture))];
    }

    private static void AssertThePortIsFree()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 5188);
        probe.Start();
    }
}
