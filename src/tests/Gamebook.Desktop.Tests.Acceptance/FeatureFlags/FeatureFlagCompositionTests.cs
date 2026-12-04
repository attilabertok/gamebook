using Avalonia.Headless.XUnit;
using FluentAssertions;
using Gamebook.Application.BookSwitching;
using Gamebook.Desktop.Reading;
using Gamebook.Desktop.Startup;
using Gamebook.Desktop.Testing.Common.BookSwitching;
using Gamebook.Desktop.Testing.Common.FeatureFlags;
using Gamebook.Editor.Startup;
using Gamebook.Infrastructure.Logging;
using Gamebook.UI.FeatureFlags;
using Gamebook.UI.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FeatureManagement;
using MainWindow = Gamebook.Desktop.Reading.MainWindow;

namespace Gamebook.Desktop.Tests.Acceptance.FeatureFlags;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class FeatureFlagCompositionTests
{
    [AvaloniaFact]
    public async Task Reader_keeps_its_startup_snapshot_when_opening_another_book()
    {
        var setting = "true";
        var composition = new DesktopComposition(() => Capture(setting));
        using var directory = new FeatureFlagCompositionFixture();
        var startup = composition.StartDefaultBook(directory.Path).Should().BeOfType<DesktopStartupResultBase<Avalonia.Controls.Window>.Ready>().Which;
        await using var initialHost = startup.ServiceProviderHost;
        var initial = startup.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>();
        (await FeatureFlagCompositionFixture.IsExampleEnabledAsync(startup.ServiceProvider!)).Should().BeTrue();

        setting = "false";
        var selectedEntry = await directory.CreateSelectedBookAsync(TestContext.Current.CancellationToken);
        var replacement = composition.OpenBook(directory.SelectedBookPath).Should().BeOfType<DesktopStartupResultBase<MainWindow>.Ready>().Which;
        await using var replacementHost = replacement.ServiceProviderHost;

        var window = replacement.Window!;
        await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
        var reader = window.DataContext.Should().BeOfType<MainWindowViewModel>().Which;
        reader.CurrentReadingFrame.Trail.Should().ContainSingle().Which.Id.Should().Be(selectedEntry.Id);
        reader.Transcript.Should().Equal(selectedEntry.Paragraphs);
        replacement.ServiceProvider.Should().NotBeSameAs(startup.ServiceProvider);
        replacement.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>().Should().BeSameAs(initial);
        (await FeatureFlagCompositionFixture.IsExampleEnabledAsync(replacement.ServiceProvider!)).Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task Editor_keeps_its_startup_snapshot_when_opening_another_book()
    {
        var setting = "true";
        var composition = new EditorComposition(() => Capture(setting));
        using var directory = new FeatureFlagCompositionFixture();
        var startup = composition.StartDefaultBook(directory.Path).Should().BeOfType<EditorStartupResultBase<Avalonia.Controls.Window>.Ready>().Which;
        await using var initialHost = startup.ServiceProviderHost;
        var initial = startup.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>();
        (await FeatureFlagCompositionFixture.IsExampleEnabledAsync(startup.ServiceProvider!)).Should().BeTrue();

        setting = "false";
        var selectedEntry = await directory.CreateSelectedBookAsync(TestContext.Current.CancellationToken);
        var replacement = composition.OpenBook(directory.SelectedBookPath).Should().BeOfType<EditorStartupResultBase<Gamebook.Editor.Workspace.MainWindow>.Ready>().Which;
        await using var replacementHost = replacement.ServiceProviderHost;

        var window = replacement.Window!;
        await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
        var editor = window.DataContext.Should().BeOfType<Gamebook.Editor.Workspace.MainWindowViewModel>().Which;
        var loadedEntry = editor.SearchResults.Should().ContainSingle().Which;
        loadedEntry.Id.Should().Be(selectedEntry.Id);
        loadedEntry.SearchContent.Should().Be(selectedEntry.Paragraphs.Single().Text);
        replacement.ServiceProvider.Should().NotBeSameAs(startup.ServiceProvider);
        replacement.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>().Should().BeSameAs(initial);
        (await FeatureFlagCompositionFixture.IsExampleEnabledAsync(replacement.ServiceProvider!)).Should().BeTrue();
    }

    [AvaloniaTheory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Failed_candidate_keeps_the_active_provider_and_its_snapshot(ApplicationKind application)
    {
        using var directory = new FeatureFlagCompositionFixture();
        ServiceProvider? active;
        ServiceProviderHost? host;
        Func<string, ServiceProvider?> open;
        if (application == ApplicationKind.Editor)
        {
            var composition = new EditorComposition(() => Capture("true"));
            var startup = composition.StartDefaultBook(directory.Path).Should().BeOfType<EditorStartupResultBase<Avalonia.Controls.Window>.Ready>().Which;
            active = startup.ServiceProvider;
            host = startup.ServiceProviderHost;
            open = path => (composition.OpenBook(path) as EditorStartupResultBase<Gamebook.Editor.Workspace.MainWindow>.Ready)?.ServiceProvider;
        }
        else
        {
            var composition = new DesktopComposition(() => Capture("true"));
            var startup = composition.StartDefaultBook(directory.Path).Should().BeOfType<DesktopStartupResultBase<Avalonia.Controls.Window>.Ready>().Which;
            active = startup.ServiceProvider;
            host = startup.ServiceProviderHost;
            open = path => (composition.OpenBook(path) as DesktopStartupResultBase<MainWindow>.Ready)?.ServiceProvider;
        }

        await using var activeHost = host;
        var lifecycle = new TestSessionRootLifecycle<ServiceProvider>(
            (_, _) => Task.CompletedTask,
            provider => provider.DisposeAsync().AsTask(),
            _ => Task.CompletedTask,
            provider => provider.DisposeAsync());
        var switcher = new SessionRootSwitchCoordinator<ServiceProvider>(active!, lifecycle);
        var snapshot = active!.GetRequiredService<IFeatureDefinitionProvider>();
        var switching = () => switcher.SwitchAsync(
            _ => Task.FromResult(open(string.Empty) ?? throw new InvalidOperationException("Failed to open candidate")),
            TestContext.Current.CancellationToken);

        await switching.Should().ThrowAsync<InvalidOperationException>().WithMessage("Failed to open candidate");
        switcher.ActiveRoot.Should().BeSameAs(active);
        switcher.ActiveRoot.GetRequiredService<IFeatureDefinitionProvider>().Should().BeSameAs(snapshot);
        (await FeatureFlagCompositionFixture.IsExampleEnabledAsync(switcher.ActiveRoot)).Should().BeTrue();
    }

    private static EnvironmentFeatureDefinitionProvider Capture(string setting) => new(
        [new FeatureFlagDefinition("EXAMPLE")],
        key => key == "GAMEBOOK_FEATURE_EXAMPLE" ? setting : null);
}
