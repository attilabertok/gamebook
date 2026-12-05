using System.Diagnostics;
using FluentAssertions;

namespace Gamebook.Desktop.Tests.Acceptance.FeatureFlags;

// Runs the real reader/editor App on a real Avalonia desktop lifetime in a separate headless process, because the
// shared headless test session cannot survive a real lifetime shutdown. Only the process started here is touched.
public class StartupLifetimeProcessTests : IDisposable
{
    private static readonly TimeSpan StepTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan MaximumWait = TimeSpan.FromMinutes(5);
    private readonly string controlDirectory = Path.Combine(AppContext.BaseDirectory, "lifetime-" + Guid.NewGuid().ToString("N"));
    private Process? host;

    [Theory]
    [InlineData("reader")]
    [InlineData("editor")]
    public async Task Closing_the_ready_window_after_startup_exits_the_process(string application)
    {
        StartHost(application);
        await WaitForMarkerAsync("init-started");

        Mark("release");
        await WaitForEventAsync("1001");
        Mark("close");
        await WaitForExitAsync();

        host!.ExitCode.Should().Be(0);
    }

    [Theory]
    [InlineData("reader")]
    [InlineData("editor")]
    public async Task Closing_the_ready_window_waits_for_host_disposal(string application)
    {
        StartHost(application, "hold-disposal", "probe-disposal");
        await WaitForMarkerAsync("init-started");
        Mark("release");
        await WaitForEventAsync("1001");

        Mark("close");
        await WaitForMarkerAsync("dispose-started");
        await Task.Delay(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        host!.HasExited.Should().BeFalse("host disposal has not completed");

        Mark("dispose-release");
        await AssertProviderDisposalIsAwaitedAsync();

        host.ExitCode.Should().Be(0);
        ReadEvents().Should().NotContain("1003");
    }

    public void Dispose()
    {
        if (host is not null)
        {
            try
            {
                if (!host.HasExited)
                {
                    host.Kill(entireProcessTree: true);
                }
            }
            catch (InvalidOperationException)
            {
                // The child exited between the check and Kill.
            }

            host.WaitForExit(TimeSpan.FromSeconds(10));
            host.Dispose();
        }

        if (Directory.Exists(controlDirectory))
        {
            Directory.Delete(controlDirectory, recursive: true);
        }
    }

    private string HostAssemblyPath()
    {
        var baseDirectory = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
        var framework = baseDirectory.Name;
        var configuration = baseDirectory.Parent!.Name;
        var path = Path.GetFullPath(Path.Combine(
            baseDirectory.FullName,
            "..",
            "..",
            "..",
            "Gamebook.Desktop.Tests.LifetimeHost",
            configuration,
            framework,
            "Gamebook.Desktop.Tests.LifetimeHost.dll"));
        File.Exists(path).Should().BeTrue("the lifetime host project is built before the acceptance tests run");
        return path;
    }

    private void StartHost(string application, params string[] modes)
    {
        Directory.CreateDirectory(controlDirectory);
        var startInfo = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in new[] { HostAssemblyPath(), application, controlDirectory }.Concat(modes))
        {
            startInfo.ArgumentList.Add(argument);
        }

        host = Process.Start(startInfo)!;
    }

    private async Task AssertProviderDisposalIsAwaitedAsync()
    {
        await WaitForMarkerAsync("probe-dispose-started");
        await Task.Delay(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        host!.HasExited.Should().BeFalse("service provider disposal has not completed");
        ReadEvents().Should().NotContain("1003");
        File.Exists(Path.Combine(controlDirectory, "probe-disposed")).Should().BeFalse();

        Mark("probe-release");
        await WaitForExitAsync();
        File.Exists(Path.Combine(controlDirectory, "probe-disposed")).Should().BeTrue("the provider disposal finished before the process exited");
    }

    // The host appends to these logs while they are read, so open them without excluding the writer.
    private string[] ReadLines(string path)
    {
        if (!File.Exists(path))
        {
            return [];
        }

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
    }

    private void Mark(string name) => File.WriteAllText(Path.Combine(controlDirectory, name), string.Empty);

    private string[] ReadEvents()
    {
        return ReadLines(Path.Combine(controlDirectory, "events.log"));
    }

    private Task WaitForMarkerAsync(string name) =>
        WaitUntilAsync(() => File.Exists(Path.Combine(controlDirectory, name)), name);

    private Task WaitForEventAsync(string id) => WaitUntilAsync(() => ReadEvents().Contains(id), "event " + id);

    private Task WaitForExitAsync() => WaitUntilAsync(() => host!.HasExited, "host exit");

    // Startup (database creation, migration, JIT) is CPU-bound, so its wall-clock time grows with machine load. The
    // host is only considered stuck when it stops consuming CPU for a whole step, or exits without reaching the
    // awaited state; MaximumWait only backstops a host that spins forever.
    private async Task WaitUntilAsync(Func<bool> condition, string description)
    {
        var started = DateTime.UtcNow;
        var lastProgress = started;
        var lastCpu = host!.TotalProcessorTime;
        while (!condition())
        {
            var now = DateTime.UtcNow;
            if (host.HasExited)
            {
                throw new InvalidOperationException($"Host exited with code {host.ExitCode} while waiting for {description}");
            }

            var cpu = host.TotalProcessorTime;
            if (cpu > lastCpu)
            {
                lastCpu = cpu;
                lastProgress = now;
            }

            if (now - lastProgress > StepTimeout || now - started > MaximumWait)
            {
                throw new TimeoutException("Timed out waiting for " + description);
            }

            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }
}