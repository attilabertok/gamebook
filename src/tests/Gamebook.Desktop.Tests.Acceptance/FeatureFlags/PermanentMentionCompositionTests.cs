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
using Gamebook.Desktop.StartingEntry;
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
public sealed class PermanentMentionCompositionTests
{
    [AvaloniaFact]
    public async Task Reader_host_switches_to_saved_alias_book_and_follows_choice()
    {
        using var directory = new FeatureFlagCompositionFixture();
        var opening = await directory.CreateMentionBookAsync(TestContext.Current.CancellationToken);
        using var theme = new ApplicationThemeScope(new FluentTheme());
        var lifetime = new SafeLifetime();
        var app = new Gamebook.Desktop.Startup.App(
            new DesktopComposition(ApplicationLogHost.Silent),
            NullLogger<Gamebook.Desktop.Startup.App>.Instance,
            directory.Path)
        {
            ApplicationLifetime = lifetime,
        };
        app.OnFrameworkInitializationCompleted();
        var original = lifetime.MainWindow.Should().BeOfType<MainWindow>().Which;
        try
        {
            original.Show();
            Dispatcher.UIThread.RunJobs();
            original.OwnedWindows.OfType<EntryPickerDialog>().Single().Close();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            await original.FindControl<Gamebook.UI.BookSelection.RecentBooksMenuItem>("RecentBooksMenu")!
                .OpenBookAsync!(directory.SelectedBookPath).WaitAsync(TimeSpan.FromSeconds(30));

            var replacement = lifetime.MainWindow.Should().BeOfType<MainWindow>().Which;
            replacement.Should().NotBeSameAs(original);
            original.IsVisible.Should().BeFalse();
            var reader = replacement.DataContext.Should().BeOfType<MainWindowViewModel>().Which;
            reader.Transcript.Should().Equal(opening.Paragraphs);
            reader.Palette.Resolve("Mira").Should().Be(NameColor.FromRgb(12, 34, 56));
            new StoryTextBlock { Item = reader.Story[0] }.Inlines!.Text.Should().Be("the captain");
            reader.CurrentChoices.Single().Text.Should().Be("@[Mira](the captain)");
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            replacement.UpdateLayout();
            var choice = replacement.GetVisualDescendants().OfType<ChoiceButton>().Single();
            AutomationProperties.GetName(choice).Should().Be("the captain");
            var followed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnReaderChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
            {
                if (reader.CurrentReadingFrame.Trail.Length == 2)
                {
                    followed.TrySetResult();
                }
            }

            reader.PropertyChanged += OnReaderChanged;
            try
            {
                choice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await followed.Task.WaitAsync(TimeSpan.FromSeconds(30));
            }
            finally
            {
                reader.PropertyChanged -= OnReaderChanged;
            }

            reader.CurrentReadingFrame.Trail[^1].Id.Should().Be(opening.Choices.Single().Target);
            reader.Story.Single(item => item.IsChoice).SourceText.Should().Be("@[Mira](the captain)");
        }
        finally
        {
            lifetime.MainWindow?.Close();
            await lifetime.ShutdownCalled.Task.WaitAsync(TimeSpan.FromSeconds(30));
        }
    }

    [AvaloniaFact]
    public async Task Editor_host_cancels_dirty_switch_then_opens_saved_alias_book()
    {
        using var directory = new FeatureFlagCompositionFixture();
        var opening = await directory.CreateMentionBookAsync(TestContext.Current.CancellationToken);
        using var theme = new ApplicationThemeScope(new FluentTheme());
        var confirmation = new SwitchConfirmation();
        var lifetime = new SafeLifetime();
        var app = new Gamebook.Editor.Startup.App(
            new EditorComposition(
                ApplicationLogHost.Silent,
                null,
                null,
                services => services.AddSingleton<IEditorDraftConfirmationService>(confirmation)),
            NullLogger<Gamebook.Editor.Startup.App>.Instance,
            directory.Path)
        {
            ApplicationLifetime = lifetime,
        };
        app.OnFrameworkInitializationCompleted();
        var original = lifetime.MainWindow.Should().BeOfType<Gamebook.Editor.Workspace.MainWindow>().Which;
        try
        {
            await original.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
            original.Show();
            var editor = original.DataContext.Should().BeOfType<Gamebook.Editor.Workspace.MainWindowViewModel>().Which;
            editor.EntryEditor.Prose = "Unsaved @[Mira](draft)";
            editor.EntryEditor.HasUnsavedChanges.Should().BeTrue();
            var open = original.FindControl<Gamebook.UI.BookSelection.RecentBooksMenuItem>("RecentBooksMenu")!.OpenBookAsync!;
            await open(directory.SelectedBookPath).WaitAsync(TimeSpan.FromSeconds(30));
            lifetime.MainWindow.Should().BeSameAs(original);
            editor.EntryEditor.Prose.Should().Be("Unsaved @[Mira](draft)");
            editor.EntryEditor.HasUnsavedChanges.Should().BeTrue();
            confirmation.PromptCount.Should().Be(1);
            confirmation.Decision = UnsavedChangesDecision.Discard;
            await open(directory.SelectedBookPath).WaitAsync(TimeSpan.FromSeconds(30));
            confirmation.PromptCount.Should().Be(2);

            var replacement = lifetime.MainWindow.Should().BeOfType<Gamebook.Editor.Workspace.MainWindow>().Which;
            replacement.Should().NotBeSameAs(original);
            original.IsVisible.Should().BeFalse();
            var newEditor = replacement.DataContext.Should().BeOfType<Gamebook.Editor.Workspace.MainWindowViewModel>().Which;
            (await newEditor.SelectEntryAsync(opening.Id, TestContext.Current.CancellationToken)).Should().BeTrue();
            var preview = await newEditor.EntryEditor.CreatePreviewAsync(TestContext.Current.CancellationToken);
            preview.Paragraphs.Should().Equal(opening.Paragraphs.Select(paragraph => paragraph.Text));
            await AssertPreviewMentionOpensCharacterAsync(preview, "the captain", NameColor.FromRgb(12, 34, 56));
            await AssertPreviewChoiceNavigatesAsync(preview, "Edit target: the captain", opening.Choices.Single().Target);
            var playtest = (await newEditor.CreatePlaytestAsync(TestContext.Current.CancellationToken)).Match(
                static value => value,
                error => throw new InvalidOperationException(error.ToString()));
            await playtest.StartAsync(opening.Id, TestContext.Current.CancellationToken);
            playtest.StorySourceTexts.Should().Contain("@[Mira](the captain)");
            await AssertPlaytestMentionOpensCharacterAsync(playtest, "the captain", NameColor.FromRgb(12, 34, 56));
            await AssertPlaytestChoiceNavigatesAsync(playtest, "the captain", opening.Choices.Single().Target);
        }
        finally
        {
            confirmation.Decision = UnsavedChangesDecision.Discard;
            lifetime.MainWindow?.Close();
            await lifetime.ShutdownCalled.Task.WaitAsync(TimeSpan.FromSeconds(30));
        }
    }

    [AvaloniaFact]
    public async Task Aliases_work_in_reader_preview_and_playtest_after_book_switch()
    {
        using var directory = new FeatureFlagCompositionFixture();
        var opening = await directory.CreateMentionBookAsync(TestContext.Current.CancellationToken);
        using var readerTheme = new ApplicationThemeScope(new FluentTheme());

        var readerComposition = new DesktopComposition(ApplicationLogHost.Silent);
        var readerStartup = readerComposition.StartDefaultBook(directory.Path)
            .Should().BeOfType<DesktopStartupResultBase<Avalonia.Controls.Window>.Ready>().Which;
        await using var initialReaderHost = readerStartup.ServiceProviderHost;
        var initialReaderFlags = readerStartup.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>();
        var readerReplacement = readerComposition.OpenBook(directory.SelectedBookPath)
            .Should().BeOfType<DesktopStartupResultBase<MainWindow>.Ready>().Which;
        await using var readerHost = readerReplacement.ServiceProviderHost;
        var readerWindow = readerReplacement.Window!;
        await readerWindow.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
        var reader = readerWindow.DataContext.Should().BeOfType<MainWindowViewModel>().Which;

        readerReplacement.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>().Should().BeSameAs(initialReaderFlags);
        reader.Transcript.Should().Equal(opening.Paragraphs);
        reader.Story.SelectMany(item => item.Lines).First().Text.Should().Be(opening.Paragraphs[0].Text);
        CharacterMentionParser.RenderText(opening.Paragraphs[0].Text)
            .Should().Be("the captain");
        reader.Palette.Resolve("Mira").Should().Be(NameColor.FromRgb(12, 34, 56));
        CharacterMentionParser.RenderText(opening.Paragraphs[1].Text)
            .Should().Be("@[Mira](the captain)");
        CharacterMentionParser.RenderText(opening.Paragraphs[2].Text)
            .Should().Be("@[Missing]()");
        var malformedMentions = CharacterMentionParser.Find(opening.Paragraphs[2].Text);
        malformedMentions.Should().BeEmpty();

        reader.CurrentChoices.Single().Text.Should().Be("@[Mira](the captain)");
        var savedParagraphs = opening.Paragraphs.Select(paragraph => paragraph.Text).ToArray();
        var renderedParagraphs = reader.Story
            .Where(item => savedParagraphs.Contains(item.SourceText, StringComparer.Ordinal))
            .Select(item => new StoryTextBlock { Item = item })
            .ToArray();
        renderedParagraphs.Select(block => block.Inlines!.Text)
            .Should().Equal(
                "the captain",
                "@[Mira](the captain)",
                "@[Missing]()");
        var mentionRun = renderedParagraphs[0].Inlines!.OfType<Run>()
            .Single(run => run.Text == "the captain");
        mentionRun.Foreground.Should().BeOfType<SolidColorBrush>().Which.Color
            .Should().Be(Color.FromRgb(12, 34, 56));
        AutomationProperties.GetName(renderedParagraphs[0]).Should().Contain("Mira");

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
            choiceLabel.Inlines!.Text.Should().Be("the captain");
            choiceLabel.Inlines.OfType<Run>().Single(run => run.Text == "the captain")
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

        var editorComposition = new EditorComposition(ApplicationLogHost.Silent);
        var editorStartup = editorComposition.StartDefaultBook(directory.Path)
            .Should().BeOfType<EditorStartupResultBase<Avalonia.Controls.Window>.Ready>().Which;
        await using var initialEditorHost = editorStartup.ServiceProviderHost;
        var initialEditorFlags = editorStartup.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>();
        var editorReplacement = editorComposition.OpenBook(directory.SelectedBookPath)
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

        preview.Paragraphs.Should().Equal(opening.Paragraphs.Select(paragraph => paragraph.Text));
        var expectedRenderedParagraphs = new[]
        {
            "the captain",
            "@[Mira](the captain)",
            "@[Missing]()",
        };
        preview.Paragraphs.Select(text => CharacterMentionParser.RenderText(text))
            .Should().Equal(expectedRenderedParagraphs);
        playtest.Story
            .Select((lines, index) => new { Lines = lines, SourceText = playtest.StorySourceTexts[index] })
            .Where(item => savedParagraphs.Contains(item.SourceText, StringComparer.Ordinal))
            .Select(item => CharacterMentionParser.RenderText(
                string.Join("\n", item.Lines.Select(line => line.Text))))
            .Should().Equal(expectedRenderedParagraphs);

        await AssertPreviewMentionOpensCharacterAsync(
            preview,
            "the captain",
            NameColor.FromRgb(12, 34, 56));
        await AssertPreviewChoiceNavigatesAsync(
            preview,
            "Edit target: the captain",
            opening.Choices.Single().Target);
        await AssertPlaytestMentionOpensCharacterAsync(
            playtest,
            "the captain",
            NameColor.FromRgb(12, 34, 56));
        await AssertPlaytestChoiceNavigatesAsync(
            playtest,
            "the captain",
            opening.Choices.Single().Target);

        var authoring = editor.EntryEditor.AuthoringService;
        var references = (await authoring.LoadCharacterReferencesAsync(TestContext.Current.CancellationToken)).Match(
            static value => value,
            error => throw new InvalidOperationException(error.ToString()));
        references.ForName("Mira").Select(reference => reference.Excerpt)
            .Should().Equal("the captain");
        references.ForName("Missing").Should().HaveCount(0);

        var validation = (await authoring.ValidateGamebookAsync(
            Option<EntryId>.Some(opening.Id),
            TestContext.Current.CancellationToken)).Match(
            static value => value,
            error => throw new InvalidOperationException(error.ToString()));
        validation.Where(issue => issue.Code == "unknown-character-mention")
            .Select(issue => issue.Message)
            .Should().HaveCount(0);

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

    private sealed class SwitchConfirmation : IEditorDraftConfirmationService
    {
        public UnsavedChangesDecision Decision { get; set; } = UnsavedChangesDecision.Cancel;

        public int PromptCount { get; private set; }

        public Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(Window? owner, CancellationToken cancellationToken = default)
        {
            PromptCount++;
            return Task.FromResult(Decision);
        }

        public Task<bool> ConfirmDiscardDraftAsync(Window? owner, CancellationToken cancellationToken = default) =>
            Task.FromResult(Decision == UnsavedChangesDecision.Discard);
    }

    private sealed class SafeLifetime : ClassicDesktopStyleApplicationLifetime, IClassicDesktopStyleApplicationLifetime
    {
        public TaskCompletionSource ShutdownCalled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        void IControlledApplicationLifetime.Shutdown(int exitCode) => ShutdownCalled.TrySetResult();

        bool IClassicDesktopStyleApplicationLifetime.TryShutdown(int exitCode)
        {
            ShutdownCalled.TrySetResult();
            return true;
        }
    }
}
