using System.Diagnostics;
using FluentAssertions;

namespace Gamebook.Desktop.Tests.Acceptance.FeatureFlags;

// Runs the real reader/editor App on a real Avalonia desktop lifetime in a separate headless process, because the
// shared headless test session cannot survive a real lifetime shutdown. Only the process started here is touched.
public class StartupLifetimeProcessTests : IDisposable
{
    // Startup (database creation, migration, JIT) took about 5 s on an idle machine; whether load explains the earlier
    // timeouts is unproven, so it gets a generous wall-clock phase deadline. Phases that only react to a marker are bounded tightly. The whole test is bounded by
    // TestBudget, and the host is told to wait longer than that so the parent always reports the failure first.
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(90);
    private static readonly TimeSpan ResponsiveTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan TestBudget = TimeSpan.FromMinutes(3);
    private readonly string controlDirectory = Path.Combine(AppContext.BaseDirectory, "lifetime-" + Guid.NewGuid().ToString("N"));
    private TimeSpan hostMarkerTimeout = TestBudget + TimeSpan.FromMinutes(1);
    private Process? host;
    private HostPhaseWaiter? waiter;

    [Theory]
    [InlineData("reader")]
    [InlineData("editor")]
    public async Task Closing_the_ready_window_after_startup_exits_the_process(string application)
    {
        StartHost(application);
        await WaitForMarkerAsync("init-started", StartupTimeout);

        Mark("release");
        await WaitForEventAsync("1001", StartupTimeout);
        Mark("close");
        await WaitForMarkerAsync("close-processed", ResponsiveTimeout);
        await WaitForExitAsync();

        host!.ExitCode.Should().Be(0);
        waiter!.EnsureWithinBudget();
    }

    [Fact]
    public async Task An_abandoned_host_exits_through_its_watchdog()
    {
        hostMarkerTimeout = TimeSpan.FromSeconds(3);
        StartHost("reader");

        // The watchdog starts with the host and does not depend on how far startup has progressed.
        await WaitForExitAsync();

        host!.ExitCode.Should().Be(3);
    }

    [Theory]
    [InlineData("reader")]
    [InlineData("editor")]
    public async Task Closing_the_ready_window_waits_for_host_disposal(string application)
    {
        StartHost(application, "hold-disposal", "probe-disposal");
        await WaitForMarkerAsync("init-started", StartupTimeout);
        Mark("release");
        await WaitForEventAsync("1001", StartupTimeout);

        Mark("close");
        await WaitForMarkerAsync("close-processed", ResponsiveTimeout);
        await WaitForMarkerAsync("dispose-started", ResponsiveTimeout);
        await waiter!.PauseAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        host!.HasExited.Should().BeFalse("host disposal has not completed");

        Mark("dispose-release");
        await AssertProviderDisposalIsAwaitedAsync();

        host.ExitCode.Should().Be(0);
        ReadEvents().Should().NotContain("1003");
        waiter!.EnsureWithinBudget();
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
        foreach (var argument in new[] { HostAssemblyPath(), application, controlDirectory, $"marker-timeout={(int)hostMarkerTimeout.TotalSeconds}" }.Concat(modes))
        {
            startInfo.ArgumentList.Add(argument);
        }

        host = Process.Start(startInfo)!;
        var startedHost = host;
        waiter = new HostPhaseWaiter(() => startedHost.HasExited ? startedHost.ExitCode : null, TestBudget);
    }

    private async Task AssertProviderDisposalIsAwaitedAsync()
    {
        await WaitForMarkerAsync("probe-dispose-started", ResponsiveTimeout);
        await waiter!.PauseAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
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

    private Task WaitForMarkerAsync(string name, TimeSpan timeout) =>
        WaitUntilAsync(() => File.Exists(Path.Combine(controlDirectory, name)), "marker " + name, timeout);

    private Task WaitForEventAsync(string id, TimeSpan timeout) =>
        WaitUntilAsync(() => ReadEvents().Contains(id), "event " + id, timeout);

    private Task WaitForExitAsync() => WaitUntilAsync(() => host!.HasExited, "host exit", ResponsiveTimeout);

    private Task WaitUntilAsync(Func<bool> condition, string description, TimeSpan timeout) =>
        waiter!.WaitAsync(condition, description, timeout, TestContext.Current.CancellationToken);
}
