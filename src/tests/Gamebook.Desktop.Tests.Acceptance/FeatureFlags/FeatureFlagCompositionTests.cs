using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.BookValidation;
using Gamebook.Application.Authoring.Characters;
using Gamebook.Application.BookSwitching;
using Gamebook.Desktop.Reading;
using Gamebook.Desktop.Startup;
using Gamebook.Desktop.StoryPresentation;
using Gamebook.Desktop.Testing.Common.BookSwitching;
using Gamebook.Desktop.Testing.Common.FeatureFlags;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Navigation;
using Gamebook.Editor.Playtesting;
using Gamebook.Editor.Preview;
using Gamebook.Editor.Startup;
using Gamebook.Editor.TargetSelection;
using Gamebook.Infrastructure.Logging;
using Gamebook.UI.FeatureFlags;
using Gamebook.UI.Story;
using Gamebook.UI.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.FeatureManagement;
using MainWindow = Gamebook.Desktop.Reading.MainWindow;

namespace Gamebook.Desktop.Tests.Acceptance.FeatureFlags;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class FeatureFlagCompositionTests
{
    public enum ApplicationKind
    {
        Reader,
        Editor,
    }

    [AvaloniaTheory]
    [InlineData(null, false)]
    [InlineData("false", false)]
    [InlineData("true", true)]
    public async Task Mention_alias_flag_configures_reader_preview_and_playtest_before_book_open(
        string? initialSetting,
        bool expectedEnabled)
    {
        using var directory = new FeatureFlagCompositionFixture();
        var opening = await directory.CreateMentionBookAsync(TestContext.Current.CancellationToken);
        var expectedSyntax = expectedEnabled ? MentionSyntax.Aliases : MentionSyntax.Legacy;
        var replacementSetting = expectedEnabled ? "false" : "true";
        using var readerTheme = new ApplicationThemeScope(new FluentTheme());

        var readerFlags = new MutableFeatureDefinitionProvider(initialSetting);
        var readerComposition = new DesktopComposition(() => readerFlags);
        var readerStartup = (await readerComposition.StartDefaultBookAsync(directory.Path))
            .Should().BeOfType<DesktopStartupResultBase<Avalonia.Controls.Window>.Ready>().Which;
        await using var initialReaderHost = readerStartup.ServiceProviderHost;
        var initialReaderFlags = readerStartup.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>();
        (await FeatureFlagCompositionFixture.IsMentionAliasesEnabledAsync(readerStartup.ServiceProvider)).Should().Be(expectedEnabled);
        readerFlags.Value = replacementSetting;
        var readerReplacement = (await readerComposition.OpenBookAsync(directory.SelectedBookPath))
            .Should().BeOfType<DesktopStartupResultBase<MainWindow>.Ready>().Which;
        await using var readerHost = readerReplacement.ServiceProviderHost;
        var readerWindow = readerReplacement.Window!;
        await readerWindow.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
        var reader = readerWindow.DataContext.Should().BeOfType<MainWindowViewModel>().Which;

        readerReplacement.ServiceProvider!.GetRequiredService<MentionSyntax>().Should().Be(expectedSyntax);
        reader.MentionSyntax.Should().Be(expectedSyntax);
        readerReplacement.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>().Should().BeSameAs(initialReaderFlags);
        reader.Transcript.Should().Equal(opening.Paragraphs);
        reader.Story.SelectMany(item => item.Lines).First().Text.Should().Be(opening.Paragraphs[0].Text);
        CharacterMentionParser.RenderText(opening.Paragraphs[0].Text, reader.Story[0].Syntax)
            .Should().Be(expectedEnabled ? "the captain" : "Mira(the captain)");
        reader.Palette.Resolve("Mira").Should().Be(NameColor.FromRgb(12, 34, 56));
        CharacterMentionParser.RenderText(opening.Paragraphs[1].Text, expectedSyntax)
            .Should().Be("@[Mira](the captain)");
        CharacterMentionParser.RenderText(opening.Paragraphs[2].Text, expectedSyntax)
            .Should().Be(expectedEnabled ? "@[Missing]()" : "Missing()");
        var malformedMentions = CharacterMentionParser.Find(opening.Paragraphs[2].Text, expectedSyntax);
        if (expectedEnabled)
        {
            malformedMentions.Should().BeEmpty();
        }
        else
        {
            malformedMentions.Select(mention => mention.Name).Should().Equal("Missing");
        }

        reader.CurrentChoices.Single().Text.Should().Be("@[Mira](the captain)");
        var savedParagraphs = opening.Paragraphs.Select(paragraph => paragraph.Text).ToArray();
        var renderedParagraphs = reader.Story
            .Where(item => savedParagraphs.Contains(item.SourceText, StringComparer.Ordinal))
            .Select(item => new StoryTextBlock { Item = item })
            .ToArray();
        renderedParagraphs.Select(block => block.Inlines!.Text)
            .Should().Equal(
                expectedEnabled ? "the captain" : "Mira(the captain)",
                "@[Mira](the captain)",
                expectedEnabled ? "@[Missing]()" : "Missing()");
        var mentionRun = renderedParagraphs[0].Inlines!.OfType<Run>()
            .Single(run => run.Text == (expectedEnabled ? "the captain" : "Mira"));
        mentionRun.Foreground.Should().BeOfType<SolidColorBrush>().Which.Color
            .Should().Be(Color.FromRgb(12, 34, 56));
        if (expectedEnabled)
        {
            AutomationProperties.GetName(renderedParagraphs[0]).Should().Contain("Mira");
        }

        try
        {
            readerWindow.Show();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            var currentChoices = readerWindow.FindControl<ItemsControl>("CurrentChoicesControl")!;
            currentChoices.Items.Count.Should().Be(1);
            currentChoices.ApplyTemplate();
            readerWindow.UpdateLayout();
            var choiceButton = readerWindow.GetVisualDescendants().OfType<ChoiceButton>().Single();
            var choiceLabel = choiceButton.Content.Should().BeOfType<TextBlock>().Which;
            choiceLabel.Inlines!.Text.Should().Be(expectedEnabled ? "the captain" : "Mira(the captain)");
            choiceLabel.Inlines.OfType<Run>().Single(run => run.Text == (expectedEnabled ? "the captain" : "Mira"))
                .Foreground.Should().BeOfType<SolidColorBrush>().Which.Color
                .Should().Be(Color.FromRgb(12, 34, 56));
            var readerChoiceCompleted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnReaderChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
            {
                _ = sender;
                _ = args;
                if (reader.CurrentReadingFrame.Trail.Length == 2)
                {
                    readerChoiceCompleted.TrySetResult();
                }
            }

            reader.PropertyChanged += OnReaderChanged;
            try
            {
                choiceButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await readerChoiceCompleted.Task.WaitAsync(TestContext.Current.CancellationToken);
            }
            finally
            {
                reader.PropertyChanged -= OnReaderChanged;
            }

            reader.CurrentReadingFrame.Trail[^1].Id.Should().Be(opening.Choices.Single().Target);
            reader.Story.Single(item => item.IsChoice).Lines.Single().Text.Should().Be("@[Mira](the captain)");
        }
        finally
        {
            readerWindow.Close();
        }

        var editorFlags = new MutableFeatureDefinitionProvider(initialSetting);
        var editorComposition = new EditorComposition(() => editorFlags);
        var editorStartup = (await editorComposition.StartDefaultBookAsync(directory.Path))
            .Should().BeOfType<EditorStartupResultBase<Avalonia.Controls.Window>.Ready>().Which;
        await using var initialEditorHost = editorStartup.ServiceProviderHost;
        var initialEditorFlags = editorStartup.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>();
        (await FeatureFlagCompositionFixture.IsMentionAliasesEnabledAsync(editorStartup.ServiceProvider)).Should().Be(expectedEnabled);
        editorFlags.Value = replacementSetting;
        var editorReplacement = (await editorComposition.OpenBookAsync(directory.SelectedBookPath))
            .Should().BeOfType<EditorStartupResultBase<Gamebook.Editor.Workspace.MainWindow>.Ready>().Which;
        await using var editorHost = editorReplacement.ServiceProviderHost;
        var editorWindow = editorReplacement.Window!;
        await editorWindow.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
        var editor = editorWindow.DataContext.Should().BeOfType<Gamebook.Editor.Workspace.MainWindowViewModel>().Which;
        editorReplacement.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>().Should().BeSameAs(initialEditorFlags);
        var savedEntry = editor.SearchResults.Should().ContainSingle(item => item.Id == opening.Id).Which;
        (await editor.SelectEntryAsync(savedEntry.Id, TestContext.Current.CancellationToken)).Should().BeTrue();
        var savedChoice = (await editorReplacement.ServiceProvider!.GetRequiredService<IGamebookStore>()
            .LoadEntry(opening.Id, TestContext.Current.CancellationToken)).Match(
            static value => value,
            error => throw new InvalidOperationException(error.ToString()));
        savedChoice.Choices.Single().Text.Should().Be("@[Mira](the captain)");

        var preview = await editor.EntryEditor.CreatePreviewAsync(TestContext.Current.CancellationToken);
        var playtestResult = await editor.CreatePlaytestAsync(TestContext.Current.CancellationToken);
        var playtest = playtestResult.Match(
            static value => value,
            error => throw new InvalidOperationException(error.ToString()));
        await playtest.StartAsync(opening.Id, TestContext.Current.CancellationToken);

        preview.Syntax.Should().Be(expectedSyntax);
        playtest.Syntax.Should().Be(expectedSyntax);
        preview.Paragraphs.Should().Equal(opening.Paragraphs.Select(paragraph => paragraph.Text));
        editor.EntryEditor.AuthoringService.MentionSyntax.Should().Be(expectedSyntax);
        var expectedRenderedParagraphs = new[]
        {
            expectedEnabled ? "the captain" : "Mira(the captain)",
            "@[Mira](the captain)",
            expectedEnabled ? "@[Missing]()" : "Missing()",
        };
        preview.Paragraphs.Select(text => CharacterMentionParser.RenderText(text, preview.Syntax))
            .Should().Equal(expectedRenderedParagraphs);
        playtest.Story
            .Select((lines, index) => new { Lines = lines, SourceText = playtest.StorySourceTexts[index] })
            .Where(item => savedParagraphs.Contains(item.SourceText, StringComparer.Ordinal))
            .Select(item => CharacterMentionParser.RenderText(
                string.Join("\n", item.Lines.Select(line => line.Text)),
                playtest.Syntax))
            .Should().Equal(expectedRenderedParagraphs);

        await AssertPreviewMentionOpensCharacterAsync(
            preview,
            expectedEnabled ? "the captain" : "Mira",
            NameColor.FromRgb(12, 34, 56));
        await AssertPreviewChoiceNavigatesAsync(
            preview,
            expectedEnabled ? "Edit target: the captain" : "Edit target: Mira(the captain)",
            opening.Choices.Single().Target);
        await AssertPlaytestMentionOpensCharacterAsync(
            playtest,
            expectedEnabled ? "the captain" : "Mira",
            NameColor.FromRgb(12, 34, 56));
        await AssertPlaytestChoiceNavigatesAsync(
            playtest,
            expectedEnabled ? "the captain" : "Mira(the captain)",
            opening.Choices.Single().Target);

        var authoring = editor.EntryEditor.AuthoringService;
        var references = (await authoring.LoadCharacterReferencesAsync(TestContext.Current.CancellationToken)).Match(
            static value => value,
            error => throw new InvalidOperationException(error.ToString()));
        references.ForName("Mira").Select(reference => reference.Excerpt)
            .Should().Equal(expectedEnabled ? "the captain" : "Mira(the captain)");
        references.ForName("Missing").Should().HaveCount(expectedEnabled ? 0 : 1);

        var validation = (await authoring.ValidateGamebookAsync(
            Option<EntryId>.Some(opening.Id),
            TestContext.Current.CancellationToken)).Match(
            static value => value,
            error => throw new InvalidOperationException(error.ToString()));
        validation.Where(issue => issue.Code == "unknown-character-mention")
            .Select(issue => issue.Message)
            .Should().HaveCount(expectedEnabled ? 0 : 1);

        var mira = CharacterName.Create("Mira").Match(
            static value => value,
            error => throw new InvalidOperationException(error.ToString()));
        var renamed = (await authoring.RenameCharacterAsync(mira, "Ada", TestContext.Current.CancellationToken)).Match(
            static value => value,
            error => throw new InvalidOperationException(error.ToString()));
        renamed.Should().Be(1);
        var savedAfterRename = (await editorReplacement.ServiceProvider!.GetRequiredService<IGamebookStore>()
            .LoadEntry(opening.Id, TestContext.Current.CancellationToken)).Match(
            static value => value,
            error => throw new InvalidOperationException(error.ToString()));
        savedAfterRename.Paragraphs[0].Text.Should().Be("@[Ada](the captain)");
        savedAfterRename.Paragraphs[1].Text.Should().Be("@@[Mira](the captain)");
        savedAfterRename.Paragraphs[2].Text.Should().Be("@[Missing]()");
    }

    [AvaloniaTheory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Startup_awaits_asynchronous_feature_definition_resolution(ApplicationKind application)
    {
        using var directory = new FeatureFlagCompositionFixture();
        var definitions = new MutableFeatureDefinitionProvider("true", blockFirstLookup: true);
        Task<DesktopStartupResultBase<Window>>? readerStartup = null;
        Task<EditorStartupResultBase<Window>>? editorStartup = null;
        if (application == ApplicationKind.Reader)
        {
            readerStartup = new DesktopComposition(() => definitions).StartDefaultBookAsync(directory.Path);
        }
        else
        {
            editorStartup = new EditorComposition(() => definitions).StartDefaultBookAsync(directory.Path);
        }

        await definitions.FirstLookupStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
        Task startupTask = readerStartup is not null ? readerStartup : editorStartup!;
        startupTask.IsCompleted.Should().BeFalse();
        definitions.ReleaseFirstLookup();
        if (readerStartup is not null)
        {
            var ready = (await readerStartup.WaitAsync(TestContext.Current.CancellationToken))
                .Should().BeOfType<DesktopStartupResultBase<Window>.Ready>().Which;
            await using var host = ready.ServiceProviderHost;
        }
        else
        {
            var ready = (await editorStartup!.WaitAsync(TestContext.Current.CancellationToken))
                .Should().BeOfType<EditorStartupResultBase<Window>.Ready>().Which;
            await using var host = ready.ServiceProviderHost;
        }
    }

    [AvaloniaTheory]
    [InlineData(ApplicationKind.Reader, false)]
    [InlineData(ApplicationKind.Editor, false)]
    [InlineData(ApplicationKind.Reader, true)]
    [InlineData(ApplicationKind.Editor, true)]
    public async Task App_shows_the_ready_or_failure_window_after_async_startup(
        ApplicationKind application,
        bool failResolution)
    {
        using var directory = new FeatureFlagCompositionFixture();
        var definitions = new MutableFeatureDefinitionProvider(
            "true",
            blockFirstLookup: true,
            failure: failResolution ? new InvalidOperationException("Feature definitions failed.") : null);
        var lifetime = new SafeDesktopStyleApplicationLifetime
        {
            ShutdownMode = ShutdownMode.OnLastWindowClose,
        };
        Avalonia.Application app = application switch
        {
            ApplicationKind.Reader => new Gamebook.Desktop.Startup.App(
                new DesktopComposition(() => definitions),
                NullLogger<Gamebook.Desktop.Startup.App>.Instance,
                directory.Path),
            ApplicationKind.Editor => new Gamebook.Editor.Startup.App(
                new EditorComposition(() => definitions),
                NullLogger<Gamebook.Editor.Startup.App>.Instance,
                directory.Path),
            _ => throw new ArgumentOutOfRangeException(nameof(application)),
        };
        app.ApplicationLifetime = lifetime;

        app.OnFrameworkInitializationCompleted();
        var startupWindow = lifetime.MainWindow;
        startupWindow.Should().NotBeNull();
        startupWindow!.Show();
        await definitions.FirstLookupStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
        var startupTask = GetAppStartupTask(app);
        startupTask.IsCompleted.Should().BeFalse();

        definitions.ReleaseFirstLookup();
        await startupTask.WaitAsync(TestContext.Current.CancellationToken);

        var activeWindow = lifetime.MainWindow;
        activeWindow.Should().NotBeNull();
        var shownWindow = activeWindow!;
        shownWindow.Should().NotBeSameAs(startupWindow);
        shownWindow.IsVisible.Should().BeTrue();
        startupWindow.IsVisible.Should().BeFalse();
        if (failResolution)
        {
            shownWindow.Should().BeOfType<Gamebook.UI.Dialogs.MessageDialog>();
        }
        else
        {
            shownWindow.GetType().Should().Be(application == ApplicationKind.Reader
                ? typeof(MainWindow)
                : typeof(Gamebook.Editor.Workspace.MainWindow));
        }

        shownWindow.Close();
        if (failResolution)
        {
            lifetime.Shutdown();
        }

        await lifetime.ShutdownCalled.Task.WaitAsync(TestContext.Current.CancellationToken);
    }

    [AvaloniaTheory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task App_does_not_show_a_late_window_after_shutdown_during_startup(ApplicationKind application)
    {
        using var directory = new FeatureFlagCompositionFixture();
        var definitions = new MutableFeatureDefinitionProvider("true", blockFirstLookup: true);
        var lifetime = new SafeDesktopStyleApplicationLifetime
        {
            ShutdownMode = ShutdownMode.OnLastWindowClose,
        };
        Avalonia.Application app = application switch
        {
            ApplicationKind.Reader => new Gamebook.Desktop.Startup.App(
                new DesktopComposition(() => definitions),
                NullLogger<Gamebook.Desktop.Startup.App>.Instance,
                directory.Path),
            ApplicationKind.Editor => new Gamebook.Editor.Startup.App(
                new EditorComposition(() => definitions),
                NullLogger<Gamebook.Editor.Startup.App>.Instance,
                directory.Path),
            _ => throw new ArgumentOutOfRangeException(nameof(application)),
        };
        app.ApplicationLifetime = lifetime;

        app.OnFrameworkInitializationCompleted();
        var startupWindow = lifetime.MainWindow;
        startupWindow.Should().NotBeNull();
        startupWindow!.Show();
        await definitions.FirstLookupStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
        var startupTask = GetAppStartupTask(app);
        startupTask.IsCompleted.Should().BeFalse();

        lifetime.RaiseExit();
        lifetime.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        startupWindow.Close();
        lifetime.Shutdown();
        await startupTask.WaitAsync(TestContext.Current.CancellationToken);
        definitions.ReleaseFirstLookup();
        await definitions.FirstLookupCompleted.Task.WaitAsync(TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();

        lifetime.MainWindow.Should().BeSameAs(startupWindow);
        startupWindow.IsVisible.Should().BeFalse();
    }

    [AvaloniaTheory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task App_starts_composition_off_the_ui_thread_only_after_the_startup_window_is_shown(
        ApplicationKind application)
    {
        using var directory = new FeatureFlagCompositionFixture();
        var definitions = new MutableFeatureDefinitionProvider("true");
        var lifetime = new SafeDesktopStyleApplicationLifetime { ShutdownMode = ShutdownMode.OnLastWindowClose };
        var app = CreateApp(application, definitions, directory.Path, new StartupEventRecorder(), lifetime);

        app.OnFrameworkInitializationCompleted();
        var startupWindow = lifetime.MainWindow!;
        definitions.CaptureCount.Should().Be(0);
        definitions.FirstLookupStarted.Task.IsCompleted.Should().BeFalse();

        startupWindow.Show();
        await GetAppStartupTask(app).WaitAsync(TestContext.Current.CancellationToken);

        definitions.CapturedOnUiThread.Should().BeFalse();
        definitions.LookedUpOnUiThread.Should().BeFalse();
        lifetime.MainWindow!.IsVisible.Should().BeTrue();
        lifetime.MainWindow.Close();
        await lifetime.ShutdownCalled.Task.WaitAsync(TestContext.Current.CancellationToken);
    }

    [AvaloniaTheory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task App_discards_the_ready_host_when_the_startup_window_is_closed_during_database_initialization(
        ApplicationKind application)
    {
        using var directory = new FeatureFlagCompositionFixture();
        var definitions = new MutableFeatureDefinitionProvider("true");
        var events = new StartupEventRecorder();
        var initialization = new BlockingDatabaseInitialization(application);
        var lifetime = new SafeDesktopStyleApplicationLifetime { ShutdownMode = ShutdownMode.OnLastWindowClose };
        var app = CreateApp(application, definitions, directory.Path, events, lifetime, initialization.Initialize);

        app.OnFrameworkInitializationCompleted();
        var startupWindow = lifetime.MainWindow!;
        startupWindow.Show();
        await initialization.Started.Task.WaitAsync(TestContext.Current.CancellationToken);
        initialization.RanOnUiThread.Should().BeFalse();

        startupWindow.Close();
        lifetime.ShutdownCalled.Task.IsCompleted.Should().BeFalse();
        initialization.Release();
        await GetAppStartupTask(app).WaitAsync(TestContext.Current.CancellationToken);
        await lifetime.ShutdownCalled.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        lifetime.ShutdownExitCode.Should().Be(0);

        events.Ids.Should().Contain(StartupEventRecorder.StartupDiscarded);
        lifetime.MainWindow.Should().BeSameAs(startupWindow);
        startupWindow.IsVisible.Should().BeFalse();
    }

    [AvaloniaTheory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task App_discards_the_ready_host_and_shows_failure_when_promotion_fails(
        ApplicationKind application)
    {
        using var directory = new FeatureFlagCompositionFixture();
        var definitions = new MutableFeatureDefinitionProvider("true");
        var events = new StartupEventRecorder();
        var lifetime = new SafeDesktopStyleApplicationLifetime
        {
            ShutdownMode = ShutdownMode.OnLastWindowClose,
            FailingMainWindowAssignments = [2],
        };
        var app = CreateApp(application, definitions, directory.Path, events, lifetime);

        app.OnFrameworkInitializationCompleted();
        var startupWindow = lifetime.MainWindow!;
        startupWindow.Show();
        await GetAppStartupTask(app).WaitAsync(TestContext.Current.CancellationToken);

        events.Ids.Should().Contain(StartupEventRecorder.PromotionFailed)
            .And.Contain(StartupEventRecorder.StartupDiscarded);
        lifetime.MainWindow.Should().BeOfType<Gamebook.UI.Dialogs.MessageDialog>();
        lifetime.MainWindow!.IsVisible.Should().BeTrue();
        startupWindow.IsVisible.Should().BeFalse();
        lifetime.MainWindow.Close();
    }

    [AvaloniaTheory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task App_requests_shutdown_when_neither_the_ready_nor_the_failure_window_can_be_shown(
        ApplicationKind application)
    {
        using var directory = new FeatureFlagCompositionFixture();
        var definitions = new MutableFeatureDefinitionProvider("true");
        var events = new StartupEventRecorder();
        var lifetime = new SafeDesktopStyleApplicationLifetime
        {
            ShutdownMode = ShutdownMode.OnLastWindowClose,
            FailingMainWindowAssignments = [2, 3],
        };
        var app = CreateApp(application, definitions, directory.Path, events, lifetime);

        app.OnFrameworkInitializationCompleted();
        lifetime.MainWindow!.Show();
        await GetAppStartupTask(app).WaitAsync(TestContext.Current.CancellationToken);

        events.Ids.Should().Contain(StartupEventRecorder.StartupDiscarded);
        await lifetime.ShutdownCalled.Task.WaitAsync(TestContext.Current.CancellationToken);
        lifetime.ShutdownExitCode.Should().Be(1);
    }

    [AvaloniaFact]
    public async Task Reader_keeps_its_startup_snapshot_when_opening_another_book()
    {
        var setting = "true";
        var composition = new DesktopComposition(() => Capture(setting));
        using var directory = new FeatureFlagCompositionFixture();
        var startup = (await composition.StartDefaultBookAsync(directory.Path)).Should().BeOfType<DesktopStartupResultBase<Avalonia.Controls.Window>.Ready>().Which;
        await using var initialHost = startup.ServiceProviderHost;
        var initial = startup.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>();
        (await FeatureFlagCompositionFixture.IsExampleEnabledAsync(startup.ServiceProvider!)).Should().BeTrue();

        setting = "false";
        var selectedEntry = await directory.CreateSelectedBookAsync(TestContext.Current.CancellationToken);
        var replacement = (await composition.OpenBookAsync(directory.SelectedBookPath)).Should().BeOfType<DesktopStartupResultBase<MainWindow>.Ready>().Which;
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
        var startup = (await composition.StartDefaultBookAsync(directory.Path)).Should().BeOfType<EditorStartupResultBase<Avalonia.Controls.Window>.Ready>().Which;
        await using var initialHost = startup.ServiceProviderHost;
        var initial = startup.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>();
        (await FeatureFlagCompositionFixture.IsExampleEnabledAsync(startup.ServiceProvider!)).Should().BeTrue();

        setting = "false";
        var selectedEntry = await directory.CreateSelectedBookAsync(TestContext.Current.CancellationToken);
        var replacement = (await composition.OpenBookAsync(directory.SelectedBookPath)).Should().BeOfType<EditorStartupResultBase<Gamebook.Editor.Workspace.MainWindow>.Ready>().Which;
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
    [InlineData(null, false)]
    [InlineData("false", false)]
    [InlineData("true", true)]
    public async Task Editor_applies_captured_choice_layout_before_startup_and_book_replacement(
        string? setting,
        bool expectedEnabled)
    {
        var currentSetting = setting;
        var composition = new EditorComposition(() => CaptureChoiceLayout(currentSetting));
        using var directory = new FeatureFlagCompositionFixture();
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var startup = (await composition.StartDefaultBookAsync(directory.Path)).Should().BeOfType<EditorStartupResultBase<Avalonia.Controls.Window>.Ready>().Which;
        await using var initialHost = startup.ServiceProviderHost;
        var initialWindow = startup.Window.Should().BeOfType<Gamebook.Editor.Workspace.MainWindow>().Which;
        var initialProvider = startup.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>();
        var initialEditor = initialWindow.DataContext.Should().BeOfType<Gamebook.Editor.Workspace.MainWindowViewModel>().Which.EntryEditor;
        var initialView = initialWindow.FindControl<EntryEditorView>("EntryEditor")!;
        var addButton = initialView.FindControl<Button>("AddChoiceButton")!;
        Gamebook.Editor.Workspace.MainWindow? replacementWindow = null;
        try
        {
            addButton.IsEnabled.Should().BeFalse("the feature decision must be resolved before Add is interactive");
            addButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            initialEditor.Choices.Should().BeEmpty("the direct click handler is guarded while the setting is unresolved");

            initialWindow.SizeToContent = SizeToContent.Manual;
            initialWindow.Width = 960;
            initialWindow.Height = 640;
            initialWindow.Show();
            await initialWindow.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
            (await FeatureFlagCompositionFixture.IsChoiceLayoutEnabledAsync(startup.ServiceProvider!)).Should().Be(expectedEnabled);
            initialView.IsChoiceLayoutEnabled().Should().Be(expectedEnabled);
            AssertEditorChoiceLayout(initialWindow, expectedEnabled);
            addButton.IsEnabled.Should().BeTrue();
            if (expectedEnabled)
            {
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                Dispatcher.UIThread.RunJobs();
                initialWindow.UpdateLayout();
                var emptyAddPoint = addButton.TranslatePoint(
                    new Point(addButton.Bounds.Width / 2, addButton.Bounds.Height / 2),
                    initialWindow)!.Value;
                initialWindow.MouseMove(emptyAddPoint);
                initialWindow.MouseDown(emptyAddPoint, MouseButton.Left);
                initialWindow.MouseUp(emptyAddPoint, MouseButton.Left);
                Dispatcher.UIThread.RunJobs();
                initialWindow.UpdateLayout();
                initialEditor.Choices.Should().ContainSingle("the enabled Add action must work with an empty draft");
                initialView.GetVisualDescendants().OfType<TextBox>()
                    .Should().Contain(box => box.Name == "ChoiceTextBox"
                        && ReferenceEquals(box.DataContext, initialEditor.Choices[0])
                        && box.IsFocused);
                initialEditor.NewEntry();
                Dispatcher.UIThread.RunJobs();
            }

            var editorWindowViewModel = initialWindow.DataContext.Should().BeOfType<Gamebook.Editor.Workspace.MainWindowViewModel>().Which;
            var entryToEdit = editorWindowViewModel.SearchResults.First();
            (await editorWindowViewModel.SelectEntryAsync(entryToEdit.Id, TestContext.Current.CancellationToken)).Should().BeTrue();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            initialWindow.UpdateLayout();
            var initialChoiceCount = initialEditor.Choices.Count;
            var originalChoiceTexts = initialEditor.Choices.Select(choice => choice.Text).ToArray();
            var firstChoice = initialEditor.Choices[0];
            var originalTarget = firstChoice.Target;
            initialView.GetVisualDescendants().OfType<Button>()
                .Single(button => button.Name == "ChoiceTargetButton" && ReferenceEquals(button.DataContext, firstChoice))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            var targetDialog = initialWindow.OwnedWindows.OfType<TargetPickerDialog>().Should().ContainSingle().Which;
            var targetPicker = targetDialog.DataContext.Should().BeOfType<TargetPickerViewModel>().Which;
            var selectedTarget = targetPicker.FilteredTargets.First(option => option.EntryId != originalTarget);
            targetDialog.FindControl<ListBox>("TargetEntries")!.SelectedItem = selectedTarget;
            targetDialog.FindControl<Button>("SelectTargetButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            firstChoice.Target.Should().Be(selectedTarget.EntryId, "target picking must still update the existing choice draft");

            var secondChoice = initialEditor.Choices[1];
            initialView.GetVisualDescendants().OfType<Button>()
                .Single(button => AutomationProperties.GetName(button) == "Move choice up"
                    && ReferenceEquals(button.DataContext, secondChoice))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            initialEditor.Choices[0].Should().BeSameAs(secondChoice, "reorder actions must still operate on the shared draft collection");
            if (expectedEnabled)
            {
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                Dispatcher.UIThread.RunJobs();
                initialWindow.UpdateLayout();
                initialWindow.FindControl<TabControl>("WorkspaceTabs")!.SelectedIndex.Should().Be(0);
                initialWindow.GetVisualDescendants().Should().Contain(addButton);
                TopLevel.GetTopLevel(addButton).Should().BeSameAs(initialWindow);
                var mousePoint = addButton.TranslatePoint(
                    new Point(addButton.Bounds.Width / 2, addButton.Bounds.Height / 2),
                    initialWindow)!.Value;
                initialWindow.MouseMove(mousePoint);
                initialWindow.MouseDown(mousePoint, MouseButton.Left);
                initialWindow.MouseUp(mousePoint, MouseButton.Left);
                Dispatcher.UIThread.RunJobs();
                initialWindow.UpdateLayout();
                initialEditor.Choices.Should().HaveCount(initialChoiceCount + 1, "mouse activation must add one choice through the composed editor");

                addButton.Focus().Should().BeTrue();
                initialWindow.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                initialWindow.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                Dispatcher.UIThread.RunJobs();
                initialWindow.UpdateLayout();
                initialEditor.Choices.Should().HaveCount(initialChoiceCount + 2, "keyboard activation must use the same composed editor action");
                initialView.GetVisualDescendants().OfType<TextBox>()
                    .Should().Contain(box => box.Name == "ChoiceTextBox"
                        && ReferenceEquals(box.DataContext, initialEditor.Choices[initialEditor.Choices.Count - 1])
                        && box.IsFocused);
            }
            else
            {
                addButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                initialEditor.Choices.Should().HaveCount(initialChoiceCount + 1, "the legacy Add handler must remain functional");
            }

            if (expectedEnabled)
            {
                for (var index = 0; index < 16; index++)
                {
                    initialEditor.AddChoice().Text = $"Additional choice {index}";
                }

                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                Dispatcher.UIThread.RunJobs();
                initialWindow.UpdateLayout();
                var responsiveHost = initialView.FindControl<Control>("ResponsiveLayoutHost")!;
                var choicesViewport = initialView.FindControl<ScrollViewer>("ChoiceListViewport")!;
                var choicesHeader = initialView.FindControl<Control>("ChoicesHeader")!;
                choicesViewport.Extent.Height.Should().BeGreaterThan(choicesViewport.Viewport.Height);
                var headerPosition = choicesHeader.TranslatePoint(default, responsiveHost)!.Value;
                var addPosition = addButton.TranslatePoint(default, responsiveHost)!.Value;

                foreach (var offset in new[] { 0d, choicesViewport.ScrollBarMaximum.Y / 2, choicesViewport.ScrollBarMaximum.Y })
                {
                    choicesViewport.Offset = new Vector(0, offset);
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                    Dispatcher.UIThread.RunJobs();
                    initialWindow.UpdateLayout();

                    choicesHeader.IsEffectivelyVisible.Should().BeTrue();
                    addButton.IsEffectivelyVisible.Should().BeTrue();
                    choicesHeader.TranslatePoint(default, responsiveHost)!.Value.Should().Be(headerPosition);
                    addButton.TranslatePoint(default, responsiveHost)!.Value.Should().Be(addPosition);
                }
            }

            while (initialEditor.Choices.Count > initialChoiceCount)
            {
                var choiceToRemove = initialEditor.Choices[initialEditor.Choices.Count - 1];
                initialView.GetVisualDescendants().OfType<Button>()
                    .Single(button => AutomationProperties.GetName(button) == "Remove choice"
                        && ReferenceEquals(button.DataContext, choiceToRemove))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
            }

            initialEditor.Choices.Should().HaveCount(initialChoiceCount);
            initialEditor.Choices.Select(choice => choice.Text).Should().Equal(originalChoiceTexts[1], originalChoiceTexts[0]);
            var saveButton = initialWindow.FindControl<Button>("SaveEntryButton")!;
            var saveAndNewButton = initialWindow.FindControl<Button>("SaveAndNewEntryButton")!;
            saveButton.IsEffectivelyVisible.Should().BeTrue("the footer actions must remain reachable in both layouts");
            saveButton.Focus().Should().BeTrue();
            initialWindow.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            saveAndNewButton.IsFocused.Should().BeTrue("keyboard navigation must reach the adjacent footer action");
            initialWindow.KeyPress(Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null);
            saveButton.IsFocused.Should().BeTrue();
            (await editorWindowViewModel.SaveAsync(TestContext.Current.CancellationToken)).Should().BeTrue();

            var reopenedStartup = (await composition.OpenBookAsync(editorWindowViewModel.DatabasePath))
                .Should().BeOfType<EditorStartupResultBase<Gamebook.Editor.Workspace.MainWindow>.Ready>().Which;
            await using var reopenedHost = reopenedStartup.ServiceProviderHost;
            var reopenedWindow = reopenedStartup.Window!;
            try
            {
                await reopenedWindow.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
                var reopenedViewModel = reopenedWindow.DataContext.Should().BeOfType<Gamebook.Editor.Workspace.MainWindowViewModel>().Which;
                (await reopenedViewModel.SelectEntryAsync(entryToEdit.Id, TestContext.Current.CancellationToken)).Should().BeTrue();
                reopenedViewModel.EntryEditor.Choices.Select(choice => choice.Text).Should().Equal(originalChoiceTexts[1], originalChoiceTexts[0]);
                reopenedViewModel.EntryEditor.Choices[1].Target.Should().Be(selectedTarget.EntryId);
            }
            finally
            {
                reopenedWindow.Close();
            }

            var selectedEntry = await directory.CreateSelectedBookAsync(TestContext.Current.CancellationToken);
            var activeDatabasePath = editorWindowViewModel.DatabasePath;
            var unsavedDraft = "unsaved draft must remain on the active book";
            initialEditor.Prose = unsavedDraft;
            var recentBooksMenu = initialWindow.FindControl<Gamebook.UI.BookSelection.RecentBooksMenuItem>("RecentBooksMenu")!;
            var switchAttempt = recentBooksMenu.OpenBookAsync!(directory.SelectedBookPath);
            Dispatcher.UIThread.RunJobs();
            var draftDecisionDialog = initialWindow.OwnedWindows.OfType<DraftDecisionDialog>().Should().ContainSingle().Which;
            draftDecisionDialog.GetVisualDescendants().OfType<Button>()
                .Single(button => Equals(button.Content, "Cancel"))
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            await switchAttempt;
            initialWindow.DataContext.Should().BeSameAs(editorWindowViewModel);
            editorWindowViewModel.DatabasePath.Should().Be(activeDatabasePath);
            initialEditor.Prose.Should().Be(unsavedDraft);
            initialEditor.HasUnsavedChanges.Should().BeTrue();

            currentSetting = expectedEnabled ? "false" : "true";
            var replacement = (await composition.OpenBookAsync(directory.SelectedBookPath)).Should().BeOfType<EditorStartupResultBase<Gamebook.Editor.Workspace.MainWindow>.Ready>().Which;
            replacementWindow = replacement.Window!;
            await using var replacementHost = replacement.ServiceProviderHost;
            await replacementWindow.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);

            replacement.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>().Should().BeSameAs(initialProvider);
            (await FeatureFlagCompositionFixture.IsChoiceLayoutEnabledAsync(replacement.ServiceProvider)).Should().Be(expectedEnabled);
            replacementWindow.FindControl<EntryEditorView>("EntryEditor")!.IsChoiceLayoutEnabled().Should().Be(expectedEnabled);
            AssertEditorChoiceLayout(replacementWindow, expectedEnabled);
            replacementWindow.DataContext.Should().BeOfType<Gamebook.Editor.Workspace.MainWindowViewModel>()
                .Which.SearchResults.Should().ContainSingle().Which.Id.Should().Be(selectedEntry.Id);
        }
        finally
        {
            initialEditor.NewEntry();
            initialWindow.Close();
            replacementWindow?.Close();
            Avalonia.Application.Current.Styles.Remove(theme);
        }
    }

    [AvaloniaTheory]
    [InlineData(ApplicationKind.Reader)]
    [InlineData(ApplicationKind.Editor)]
    public async Task Failed_candidate_keeps_the_active_provider_and_its_snapshot(ApplicationKind application)
    {
        using var directory = new FeatureFlagCompositionFixture();
        ServiceProvider? active;
        ServiceProviderHost? host;
        Func<string, Task<ServiceProvider?>> open;
        if (application == ApplicationKind.Editor)
        {
            var composition = new EditorComposition(() => Capture("true"));
            var startup = (await composition.StartDefaultBookAsync(directory.Path)).Should().BeOfType<EditorStartupResultBase<Avalonia.Controls.Window>.Ready>().Which;
            active = startup.ServiceProvider;
            host = startup.ServiceProviderHost;
            open = async path => ((await composition.OpenBookAsync(path)) as EditorStartupResultBase<Gamebook.Editor.Workspace.MainWindow>.Ready)?.ServiceProvider;
        }
        else
        {
            var composition = new DesktopComposition(() => Capture("true"));
            var startup = (await composition.StartDefaultBookAsync(directory.Path)).Should().BeOfType<DesktopStartupResultBase<Avalonia.Controls.Window>.Ready>().Which;
            active = startup.ServiceProvider;
            host = startup.ServiceProviderHost;
            open = async path => ((await composition.OpenBookAsync(path)) as DesktopStartupResultBase<MainWindow>.Ready)?.ServiceProvider;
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
            async _ => await open(string.Empty) ?? throw new InvalidOperationException("Failed to open candidate"),
            TestContext.Current.CancellationToken);

        await switching.Should().ThrowAsync<InvalidOperationException>().WithMessage("Failed to open candidate");
        switcher.ActiveRoot.Should().BeSameAs(active);
        switcher.ActiveRoot.GetRequiredService<IFeatureDefinitionProvider>().Should().BeSameAs(snapshot);
        (await FeatureFlagCompositionFixture.IsExampleEnabledAsync(switcher.ActiveRoot)).Should().BeTrue();
    }

    private static async Task AssertPreviewMentionOpensCharacterAsync(
        EntryPreview preview,
        string visibleText,
        NameColor color)
    {
        var owner = new Avalonia.Controls.Window();
        var dialog = new EntryPreviewDialog();
        dialog.Styles.Add(new FluentTheme());
        owner.Show();
        try
        {
            var navigation = dialog.ShowNavigationAsync(owner, preview, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
            dialog.UpdateLayout();
            var link = dialog.GetVisualDescendants().OfType<Button>()
                .First(button => AutomationProperties.GetName(button) == "Mira");
            link.Content.Should().Be(visibleText);
            link.Foreground.Should().BeOfType<SolidColorBrush>().Which.Color
                .Should().Be(Color.FromRgb(color.R, color.G, color.B));
            ControlAutomationPeer.CreatePeerForElement(link)!.GetName().Should().Be("Mira");
            link.Focus().Should().BeTrue();
            dialog.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
            dialog.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
            Dispatcher.UIThread.RunJobs();
            (await navigation.WaitAsync(TestContext.Current.CancellationToken)).Match(
                intent => intent.Should().BeOfType<EditorNavigationIntentBase.OpenCharacter>().Which.Name,
                () => throw new InvalidOperationException()).Should().Be("Mira");
        }
        finally
        {
            dialog.Close();
            owner.Close();
        }
    }

    private static async Task AssertPlaytestMentionOpensCharacterAsync(
        PlaytestViewModel playtest,
        string visibleText,
        NameColor color)
    {
        var owner = new Avalonia.Controls.Window();
        var dialog = new PlaytestDialog();
        dialog.Styles.Add(new FluentTheme());
        owner.Show();
        try
        {
            var navigation = dialog.ShowNavigationAsync(owner, playtest, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
            dialog.UpdateLayout();
            var link = dialog.GetVisualDescendants().OfType<Button>()
                .First(button => AutomationProperties.GetName(button) == "Mira");
            link.Content.Should().Be(visibleText);
            link.Foreground.Should().BeOfType<SolidColorBrush>().Which.Color
                .Should().Be(Color.FromRgb(color.R, color.G, color.B));
            ControlAutomationPeer.CreatePeerForElement(link)!.GetName().Should().Be("Mira");
            link.Focus().Should().BeTrue();
            dialog.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
            dialog.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
            Dispatcher.UIThread.RunJobs();
            (await navigation.WaitAsync(TestContext.Current.CancellationToken)).Match(
                intent => intent.Should().BeOfType<EditorNavigationIntentBase.OpenCharacter>().Which.Name,
                () => throw new InvalidOperationException()).Should().Be("Mira");
        }
        finally
        {
            dialog.Close();
            owner.Close();
        }
    }

    private static async Task AssertPreviewChoiceNavigatesAsync(
        EntryPreview preview,
        string visibleText,
        EntryId expectedTarget)
    {
        var owner = new Avalonia.Controls.Window();
        var dialog = new EntryPreviewDialog();
        dialog.Styles.Add(new FluentTheme());
        owner.Show();
        try
        {
            var navigation = dialog.ShowNavigationAsync(owner, preview, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
            dialog.UpdateLayout();
            var choice = dialog.GetVisualDescendants().OfType<ChoiceButton>()
                .Single(button => button.ChoiceText.StartsWith("Edit target:", StringComparison.Ordinal));
            choice.Content.Should().BeOfType<TextBlock>().Which.Inlines!.Text.Should().Be(visibleText);
            choice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            (await navigation.WaitAsync(TestContext.Current.CancellationToken)).Match(
                intent => intent.Should().BeOfType<EditorNavigationIntentBase.EditEntry>().Which.Target,
                () => throw new InvalidOperationException()).Should().Be(expectedTarget);
        }
        finally
        {
            dialog.Close();
            owner.Close();
        }
    }

    private static async Task AssertPlaytestChoiceNavigatesAsync(
        PlaytestViewModel playtest,
        string visibleText,
        EntryId expectedTarget)
    {
        var owner = new Avalonia.Controls.Window();
        var dialog = new PlaytestDialog();
        dialog.Styles.Add(new FluentTheme());
        owner.Show();
        try
        {
            var navigation = dialog.ShowNavigationAsync(owner, playtest, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
            dialog.UpdateLayout();
            var choice = dialog.GetVisualDescendants().OfType<ChoiceButton>().Single();
            choice.Content.Should().BeOfType<TextBlock>().Which.Inlines!.Text.Should().Be(visibleText);
            var targetLoaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnPlaytestChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
            {
                _ = sender;
                _ = args;
                if (playtest.CurrentEntryId == expectedTarget)
                {
                    targetLoaded.TrySetResult();
                }
            }

            playtest.PropertyChanged += OnPlaytestChanged;
            try
            {
                choice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await targetLoaded.Task.WaitAsync(TestContext.Current.CancellationToken);
            }
            finally
            {
                playtest.PropertyChanged -= OnPlaytestChanged;
            }

            playtest.CurrentEntryId.Should().Be(expectedTarget);
            playtest.StorySourceTexts.Should().Contain("@[Mira](the captain)");
            dialog.Close();
            (await navigation.WaitAsync(TestContext.Current.CancellationToken))
                .Match(_ => false, () => true)
                .Should().BeTrue();
        }
        finally
        {
            dialog.Close();
            owner.Close();
        }
    }

    private static Avalonia.Application CreateApp(
        ApplicationKind application,
        MutableFeatureDefinitionProvider definitions,
        string baseDirectory,
        StartupEventRecorder events,
        SafeDesktopStyleApplicationLifetime lifetime,
        Action<IServiceProvider>? initializeDatabase = null)
    {
        Avalonia.Application app = application switch
        {
            ApplicationKind.Reader => new Gamebook.Desktop.Startup.App(
                new DesktopComposition(() => definitions.Capture(), initializeDatabase),
                events.For<Gamebook.Desktop.Startup.App>(),
                baseDirectory),
            ApplicationKind.Editor => new Gamebook.Editor.Startup.App(
                new EditorComposition(() => definitions.Capture(), initializeDatabase),
                events.For<Gamebook.Editor.Startup.App>(),
                baseDirectory),
            _ => throw new ArgumentOutOfRangeException(nameof(application)),
        };
        app.ApplicationLifetime = lifetime;
        return app;
    }

    private static Task GetAppStartupTask(Avalonia.Application app) => app switch
    {
        Gamebook.Desktop.Startup.App reader => reader.StartupTask,
        Gamebook.Editor.Startup.App editor => editor.StartupTask,
        _ => throw new ArgumentOutOfRangeException(nameof(app)),
    };

    private static EnvironmentFeatureDefinitionProvider Capture(string setting) => new(
        [new FeatureFlagDefinition("EXAMPLE")],
        _ => setting);

    private static EnvironmentFeatureDefinitionProvider CaptureChoiceLayout(string? setting) => new(
        [new FeatureFlagDefinition("EXAMPLE"), new FeatureFlagDefinition("CHOICE_LAYOUT")],
        key => key switch
        {
            "GAMEBOOK_FEATURE_EXAMPLE" => "true",
            "GAMEBOOK_FEATURE_CHOICE_LAYOUT" => setting,
            _ => null,
        });

    private static void AssertEditorChoiceLayout(Gamebook.Editor.Workspace.MainWindow window, bool expectedEnabled)
    {
        var view = window.FindControl<EntryEditorView>("EntryEditor")!;
        view.FindControl<Control>("LegacyLayoutHost")!.IsVisible.Should().Be(!expectedEnabled);
        view.FindControl<Control>("ResponsiveLayoutHost")!.IsVisible.Should().Be(expectedEnabled);
    }

    private sealed class MutableFeatureDefinitionProvider : IFeatureDefinitionProvider
    {
        private readonly TaskCompletionSource firstLookupStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource firstLookupRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource firstLookupCompleted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly bool blockFirstLookup;
        private readonly Exception? failure;
        private int lookupCount;
        private int captureCount;

        public MutableFeatureDefinitionProvider(
            string? value,
            bool blockFirstLookup = false,
            Exception? failure = null)
        {
            Value = value;
            this.blockFirstLookup = blockFirstLookup;
            this.failure = failure;
            if (!blockFirstLookup)
            {
                firstLookupRelease.TrySetResult();
            }
        }

        public string? Value { get; set; }

        public int CaptureCount => captureCount;

        public bool? CapturedOnUiThread { get; private set; }

        public bool? LookedUpOnUiThread { get; private set; }

        public TaskCompletionSource FirstLookupStarted => firstLookupStarted;

        public TaskCompletionSource FirstLookupCompleted => firstLookupCompleted;

        public void ReleaseFirstLookup() => firstLookupRelease.TrySetResult();

        public MutableFeatureDefinitionProvider Capture()
        {
            Interlocked.Increment(ref captureCount);
            CapturedOnUiThread ??= Dispatcher.UIThread.CheckAccess();
            return this;
        }

        public async Task<FeatureDefinition?> GetFeatureDefinitionAsync(string featureName)
        {
            if (featureName != "CHARACTER_MENTION_ALIASES")
            {
                return null;
            }

            LookedUpOnUiThread ??= Dispatcher.UIThread.CheckAccess();
            if (blockFirstLookup && Interlocked.Increment(ref lookupCount) == 1)
            {
                firstLookupStarted.TrySetResult();
                await firstLookupRelease.Task;
            }

            if (failure is not null)
            {
                firstLookupCompleted.TrySetResult();
                throw failure;
            }

            var enabled = string.Equals(Value, "true", StringComparison.OrdinalIgnoreCase);
            var result = new FeatureDefinition
            {
                Name = featureName,
                Status = enabled ? FeatureStatus.Conditional : FeatureStatus.Disabled,
                EnabledFor = enabled ? [new FeatureFilterConfiguration { Name = "AlwaysOn" }] : [],
            };
            firstLookupCompleted.TrySetResult();
            return result;
        }

        public async IAsyncEnumerable<FeatureDefinition> GetAllFeatureDefinitionsAsync()
        {
            var definition = await GetFeatureDefinitionAsync("CHARACTER_MENTION_ALIASES");
            if (definition is not null)
            {
                yield return definition;
            }
        }
    }

    private sealed class BlockingDatabaseInitialization(ApplicationKind application)
    {
        private readonly ManualResetEventSlim release = new();

        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool? RanOnUiThread { get; private set; }

        public void Release() => release.Set();

        public void Initialize(IServiceProvider serviceProvider)
        {
            if (application == ApplicationKind.Reader)
            {
                DesktopComposition.InitializeDatabase(serviceProvider);
            }
            else
            {
                EditorComposition.InitializeDatabase(serviceProvider);
            }

            RanOnUiThread = Dispatcher.UIThread.CheckAccess();
            Started.TrySetResult();
            release.Wait(TimeSpan.FromSeconds(30));
        }
    }

    private sealed class StartupEventRecorder
    {
        public const int PromotionFailed = 1004;
        public const int StartupDiscarded = 1005;

        private readonly List<int> ids = [];

        public int[] Ids
        {
            get
            {
                lock (ids)
                {
                    return [.. ids];
                }
            }
        }

        public ILogger<T> For<T>() => new Recorder<T>(this);

        private void Record(int id)
        {
            lock (ids)
            {
                ids.Add(id);
            }
        }

        private sealed class Recorder<T>(StartupEventRecorder owner) : ILogger<T>
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter) => owner.Record(eventId.Id);
        }
    }

    private sealed class ApplicationThemeScope : IDisposable
    {
        private readonly Avalonia.Application application;
        private readonly IStyle style;

        public ApplicationThemeScope(IStyle style)
        {
            ArgumentNullException.ThrowIfNull(style);
            this.style = style;
            application = Avalonia.Application.Current
                ?? throw new InvalidOperationException("The Avalonia application has not been initialized.");
            application.Styles.Add(style);
        }

        public void Dispose() => application.Styles.Remove(style);
    }

    private sealed class SafeDesktopStyleApplicationLifetime :
        ClassicDesktopStyleApplicationLifetime,
        IClassicDesktopStyleApplicationLifetime
    {
        private readonly TaskCompletionSource shutdownCalled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private EventHandler<ControlledApplicationLifetimeExitEventArgs>? exit;
        private int mainWindowAssignments;

        event EventHandler<ControlledApplicationLifetimeExitEventArgs>? IControlledApplicationLifetime.Exit
        {
            add => exit += value;
            remove => exit -= value;
        }

        public TaskCompletionSource ShutdownCalled => shutdownCalled;

        public int ShutdownExitCode { get; private set; }

        public int[] FailingMainWindowAssignments { get; init; } = [];

        Window? IClassicDesktopStyleApplicationLifetime.MainWindow
        {
            get => MainWindow;
            set
            {
                if (FailingMainWindowAssignments.Contains(++mainWindowAssignments))
                {
                    throw new InvalidOperationException("The window could not be activated.");
                }

                MainWindow = value;
            }
        }

        public void RaiseExit() =>
            exit?.Invoke(this, new ControlledApplicationLifetimeExitEventArgs(0));

        public new void Shutdown(int exitCode = 0)
        {
            ShutdownExitCode = exitCode;
            shutdownCalled.TrySetResult();
        }

        void IControlledApplicationLifetime.Shutdown(int exitCode) => Shutdown(exitCode);

        public new bool TryShutdown(int exitCode = 0)
        {
            Shutdown(exitCode);
            return true;
        }

        bool IClassicDesktopStyleApplicationLifetime.TryShutdown(int exitCode) => TryShutdown(exitCode);
    }
}
