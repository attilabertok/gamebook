using AutoFixture;
using Avalonia.Headless.XUnit;
using FluentAssertions;
using Gamebook.Application;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Gamebook.Editor;
using Gamebook.Infrastructure.Logging;
using Gamebook.Infrastructure.Persistence;
using GameBook.Testing.Common;
using Gamebook.UI;
using Gamebook.UI.FeatureFlags;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FeatureManagement;
using Xunit.Sdk;

namespace Gamebook.Desktop.Tests.FeatureFlags;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class FeatureFlagCompositionTests
{
    [Trait("Category", "Acceptance")]
    [AvaloniaFact]
    public async Task Reader_keeps_its_startup_snapshot_when_opening_another_book()
    {
        var setting = "true";
        var composition = new DesktopComposition(() => Capture(setting));
        using var directory = new BookDirectory();
        var startup = composition.StartDefaultBook(directory.Path).Should().BeOfType<DesktopStartupResult<Avalonia.Controls.Window>.Ready>().Which;
        await using var initialHost = startup.ServiceProviderHost;
        var initial = startup.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>();
        (await IsExampleEnabledAsync(startup.ServiceProvider!)).Should().BeTrue();

        setting = "false";
        var selectedEntry = await directory.CreateSelectedBookAsync(TestContext.Current.CancellationToken);
        var replacement = composition.OpenBook(directory.SelectedBookPath).Should().BeOfType<DesktopStartupResult<MainWindow>.Ready>().Which;
        await using var replacementHost = replacement.ServiceProviderHost;

        var window = replacement.Window!;
        await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
        var reader = window.DataContext.Should().BeOfType<ViewModels.MainWindowViewModel>().Which;
        reader.CurrentReadingFrame.Trail.Should().ContainSingle().Which.Id.Should().Be(selectedEntry.Id);
        reader.Transcript.Should().Equal(selectedEntry.Paragraphs);
        replacement.ServiceProvider.Should().NotBeSameAs(startup.ServiceProvider);
        replacement.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>().Should().BeSameAs(initial);
        (await IsExampleEnabledAsync(replacement.ServiceProvider!)).Should().BeTrue();
    }

    [Trait("Category", "Acceptance")]
    [AvaloniaFact]
    public async Task Editor_keeps_its_startup_snapshot_when_opening_another_book()
    {
        var setting = "true";
        var composition = new EditorComposition(() => Capture(setting));
        using var directory = new BookDirectory();
        var startup = composition.StartDefaultBook(directory.Path).Should().BeOfType<EditorStartupResult<Avalonia.Controls.Window>.Ready>().Which;
        await using var initialHost = startup.ServiceProviderHost;
        var initial = startup.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>();
        (await IsExampleEnabledAsync(startup.ServiceProvider!)).Should().BeTrue();

        setting = "false";
        var selectedEntry = await directory.CreateSelectedBookAsync(TestContext.Current.CancellationToken);
        var replacement = composition.OpenBook(directory.SelectedBookPath).Should().BeOfType<EditorStartupResult<Gamebook.Editor.MainWindow>.Ready>().Which;
        await using var replacementHost = replacement.ServiceProviderHost;

        var window = replacement.Window!;
        await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
        var editor = window.DataContext.Should().BeOfType<Gamebook.Editor.ViewModels.MainWindowViewModel>().Which;
        var loadedEntry = editor.SearchResults.Should().ContainSingle().Which;
        loadedEntry.Id.Should().Be(selectedEntry.Id);
        loadedEntry.SearchContent.Should().Be(selectedEntry.Paragraphs.Single().Text);
        replacement.ServiceProvider.Should().NotBeSameAs(startup.ServiceProvider);
        replacement.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>().Should().BeSameAs(initial);
        (await IsExampleEnabledAsync(replacement.ServiceProvider!)).Should().BeTrue();
    }

    [Trait("Category", "Acceptance")]
    [AvaloniaTheory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Failed_candidate_keeps_the_active_provider_and_its_snapshot(ApplicationKind application)
    {
        using var directory = new BookDirectory();
        ServiceProvider? active;
        ServiceProviderHost? host;
        Func<string, ServiceProvider?> open;
        if (application == ApplicationKind.Editor)
        {
            var composition = new EditorComposition(() => Capture("true"));
            var startup = composition.StartDefaultBook(directory.Path).Should().BeOfType<EditorStartupResult<Avalonia.Controls.Window>.Ready>().Which;
            active = startup.ServiceProvider;
            host = startup.ServiceProviderHost;
            open = path => (composition.OpenBook(path) as EditorStartupResult<Gamebook.Editor.MainWindow>.Ready)?.ServiceProvider;
        }
        else
        {
            var composition = new DesktopComposition(() => Capture("true"));
            var startup = composition.StartDefaultBook(directory.Path).Should().BeOfType<DesktopStartupResult<Avalonia.Controls.Window>.Ready>().Which;
            active = startup.ServiceProvider;
            host = startup.ServiceProviderHost;
            open = path => (composition.OpenBook(path) as DesktopStartupResult<MainWindow>.Ready)?.ServiceProvider;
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
        (await IsExampleEnabledAsync(switcher.ActiveRoot)).Should().BeTrue();
    }

    [Trait("Category", "Component")]
    [Fact]
    public async Task Production_providers_leave_unregistered_features_disabled()
    {
        using var directory = new BookDirectory();
        using var reader = DesktopComposition.CreateServiceProvider(directory.Path);
        using var editor = EditorComposition.CreateServiceProvider(directory.Path);

        FeatureFlagRegistry.Definitions.Should().BeEmpty();
        (await IsExampleEnabledAsync(reader)).Should().BeFalse();
        (await IsExampleEnabledAsync(editor)).Should().BeFalse();
    }

    private static ValueTask<bool> IsExampleEnabledAsync(IServiceProvider services) =>
        services.GetRequiredService<IVariantFeatureManager>().IsEnabledAsync("EXAMPLE", TestContext.Current.CancellationToken);

    private static EnvironmentFeatureDefinitionProvider Capture(string setting) => new(
        [new FeatureFlagDefinition("EXAMPLE")],
        key => key == "GAMEBOOK_FEATURE_EXAMPLE" ? setting : null);

    private sealed class BookDirectory : IDisposable
    {
        private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("FeatureFlagComposition-");

        public string Path => directory.FullName;

        public string SelectedBookPath => System.IO.Path.Combine(Path, "selected.db");

        public async Task<Entry> CreateSelectedBookAsync(CancellationToken cancellationToken = default)
        {
            await using var services = EditorComposition.CreateServiceProviderForDatabase(SelectedBookPath);
            var created = await services.GetRequiredService<GamebookDatabaseCreator>().Create(SelectedBookPath, cancellationToken);
            created.Should().BeOfType<GamebookDatabaseCreationResult.Created>();

            var entry = new GamebookFixture().Create<Entry>();
            var saved = await services.GetRequiredService<IGamebookStore>().SaveEntry(entry, cancellationToken);
            saved.Match(value => value, error => throw new XunitException(error.ToString()));
            var start = await services.GetRequiredService<IGamebookStartEntryStore>().SaveStartEntry(Option<EntryId>.Some(entry.Id), cancellationToken);
            start.Match(value => value, error => throw new XunitException(error.ToString()));
            return entry;
        }

        public void Dispose()
        {
            foreach (var bookPath in new[] { System.IO.Path.Combine(Path, "data", "gamebook.db"), SelectedBookPath })
            {
                var settings = new SqliteConnectionStringBuilder { DataSource = bookPath };
                using var connection = new SqliteConnection(settings.ConnectionString);
                SqliteConnection.ClearPool(connection);
            }

            directory.Delete(recursive: true);
        }
    }
}
