using System.Diagnostics;
using FluentAssertions;

namespace Gamebook.Desktop.Tests.Acceptance.FeatureFlags;

// Runs the real reader/editor App on a real Avalonia desktop lifetime in a separate headless process, because the
// shared headless test session cannot survive a real lifetime shutdown. Only the process started here is touched.
public class StartupLifetimeProcessTests : IDisposable
{
    private static readonly TimeSpan StepTimeout = TimeSpan.FromSeconds(30);
    private readonly string controlDirectory = Path.Combine(AppContext.BaseDirectory, "lifetime-" + Guid.NewGuid().ToString("N"));
    private Process? host;

    [Theory]
    [InlineData("reader")]
    [InlineData("editor")]
    public async Task Closing_the_startup_window_keeps_the_process_alive_until_initialization_is_cleaned_up(string application)
    {
        StartHost(application);
        await WaitForMarkerAsync("init-started");

        Mark("close");
        await WaitForMarkerAsync("close-posted");
        await Task.Delay(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);

        host!.HasExited.Should().BeFalse("the lifetime must not end while database initialization is still running");
        File.Exists(Path.Combine(controlDirectory, "init-finished")).Should().BeFalse();

        Mark("release");
        await WaitForExitAsync();

        host.ExitCode.Should().Be(0);
        File.Exists(Path.Combine(controlDirectory, "init-finished")).Should().BeTrue();
        ReadEvents().Should().Contain("1005", "the late ready host is disposed before the process exits");
        ReadEvents().Should().NotContain("1001");
    }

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
        ReadEvents().Should().NotContain("1005");
    }

    public void Dispose()
    {
        if (host is { HasExited: false })
        {
            host.Kill(entireProcessTree: true);
        }

        host?.Dispose();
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

    private void StartHost(string application)
    {
        Directory.CreateDirectory(controlDirectory);
        host = Process.Start(new ProcessStartInfo("dotnet")
        {
            ArgumentList = { HostAssemblyPath(), application, controlDirectory },
            UseShellExecute = false,
            CreateNoWindow = true,
        })!;
    }

    private void Mark(string name) => File.WriteAllText(Path.Combine(controlDirectory, name), string.Empty);

    private string[] ReadEvents()
    {
        var path = Path.Combine(controlDirectory, "events.log");
        return File.Exists(path) ? File.ReadAllLines(path) : [];
    }

    private Task WaitForMarkerAsync(string name) =>
        WaitUntilAsync(() => File.Exists(Path.Combine(controlDirectory, name)), name);

    private Task WaitForEventAsync(string id) => WaitUntilAsync(() => ReadEvents().Contains(id), "event " + id);

    private async Task WaitForExitAsync()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(StepTimeout);
        await host!.WaitForExitAsync(timeout.Token);
    }

    private async Task WaitUntilAsync(Func<bool> condition, string description)
    {
        var deadline = DateTime.UtcNow + StepTimeout;
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("Timed out waiting for " + description);
            }

            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }
}
