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

    [Theory]
    [InlineData("reader")]
    [InlineData("editor")]
    public async Task Closing_the_startup_window_waits_for_the_late_ready_host_disposal(string application)
    {
        StartHost(application, "hold-disposal", "probe-disposal");
        await WaitForMarkerAsync("init-started");
        Mark("close");
        await WaitForMarkerAsync("close-posted");
        Mark("release");

        await WaitForMarkerAsync("dispose-started");
        await Task.Delay(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        host!.HasExited.Should().BeFalse("host disposal has not completed");
        ReadEvents().Should().NotContain("1005").And.NotContain("1003");

        Mark("dispose-release");
        await AssertProviderDisposalIsAwaitedAsync();

        host.ExitCode.Should().Be(0);
        ReadEvents().Should().Contain("1005").And.NotContain("1003");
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

    [Theory]
    [InlineData("reader")]
    [InlineData("editor")]
    public async Task Closing_the_startup_window_waits_for_a_failing_initialization_to_finish(string application)
    {
        StartHost(application, "fail-init");
        await WaitForMarkerAsync("init-started");
        Mark("close");
        await WaitForMarkerAsync("close-posted");
        await Task.Delay(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        host!.HasExited.Should().BeFalse("initialization is still running");

        Mark("release");
        await WaitForExitAsync();

        host.ExitCode.Should().Be(0);
        ReadEvents().Should().NotContain("1001");
        ReadWindows().Should().Equal(["Window"], "only the startup progress window was ever opened");
    }

    [Theory]
    [InlineData("reader")]
    [InlineData("editor")]
    public async Task Closing_the_displayed_startup_failure_window_exits_the_process(string application)
    {
        StartHost(application, "fail-init");
        await WaitForMarkerAsync("init-started");
        Mark("release");
        await WaitForMarkerAsync("window-changed");
        await Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);
        host!.HasExited.Should().BeFalse("the failure window keeps the process alive until the user closes it");

        Mark("close");
        await WaitForExitAsync();

        host.ExitCode.Should().Be(0);
        ReadEvents().Should().NotContain("1001");
        ReadWindows().Should().Equal(["Window", "MessageDialog"]);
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
        ReadEvents().Should().NotContain("1005").And.NotContain("1003");
        File.Exists(Path.Combine(controlDirectory, "probe-disposed")).Should().BeFalse();

        Mark("probe-release");
        await WaitForExitAsync();
        File.Exists(Path.Combine(controlDirectory, "probe-disposed")).Should().BeTrue("the provider disposal finished before the process exited");
    }

    private string[] ReadWindows()
    {
        return ReadLines(Path.Combine(controlDirectory, "windows.log"));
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
