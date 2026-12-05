using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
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
using Microsoft.FeatureManagement;
using MainWindow = Gamebook.Desktop.Reading.MainWindow;

namespace Gamebook.Desktop.Tests.Acceptance.FeatureFlags;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class FeatureFlagCompositionTests
{
    [AvaloniaTheory]
    [InlineData(null, false)]
    [InlineData("false", false)]
    [InlineData("true", true)]
    public async Task Mention_alias_flag_configures_reader_preview_and_playtest_before_book_open(
        string? initialSetting,
        bool expectedEnabled)
    {
        var setting = initialSetting;
        using var directory = new FeatureFlagCompositionFixture();
        var opening = await directory.CreateMentionBookAsync(TestContext.Current.CancellationToken);
        var expectedSyntax = expectedEnabled ? MentionSyntax.Aliases : MentionSyntax.Legacy;
        var replacementSetting = expectedEnabled ? "false" : "true";

        var readerComposition = new DesktopComposition(() => CaptureMentionAliases(setting));
        var readerStartup = readerComposition.StartDefaultBook(directory.Path)
            .Should().BeOfType<DesktopStartupResultBase<Avalonia.Controls.Window>.Ready>().Which;
        await using var initialReaderHost = readerStartup.ServiceProviderHost;
        var initialReaderFlags = readerStartup.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>();
        setting = replacementSetting;
        var readerReplacement = readerComposition.OpenBook(directory.SelectedBookPath)
            .Should().BeOfType<DesktopStartupResultBase<MainWindow>.Ready>().Which;
        await using var readerHost = readerReplacement.ServiceProviderHost;
        var readerWindow = readerReplacement.Window!;
        await readerWindow.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
        var reader = readerWindow.DataContext.Should().BeOfType<MainWindowViewModel>().Which;

        (await FeatureFlagCompositionFixture.IsMentionAliasesEnabledAsync(readerReplacement.ServiceProvider!)).Should().Be(expectedEnabled);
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

        var choiceButton = new ChoiceButton
        {
            ChoiceText = reader.CurrentChoices.Single().Text,
            Palette = reader.Palette,
            Syntax = reader.MentionSyntax,
        };
        var choiceLabel = choiceButton.Content.Should().BeOfType<TextBlock>().Which;
        choiceLabel.Inlines!.Text.Should().Be(expectedEnabled ? "the captain" : "Mira(the captain)");
        choiceLabel.Inlines.OfType<Run>().Single(run => run.Text == (expectedEnabled ? "the captain" : "Mira"))
            .Foreground.Should().BeOfType<SolidColorBrush>().Which.Color
            .Should().Be(Color.FromRgb(12, 34, 56));

        var editorSetting = initialSetting;
        var editorComposition = new EditorComposition(() => CaptureMentionAliases(editorSetting));
        var editorStartup = editorComposition.StartDefaultBook(directory.Path)
            .Should().BeOfType<EditorStartupResultBase<Avalonia.Controls.Window>.Ready>().Which;
        await using var initialEditorHost = editorStartup.ServiceProviderHost;
        var initialEditorFlags = editorStartup.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>();
        editorSetting = replacementSetting;
        var editorReplacement = editorComposition.OpenBook(directory.SelectedBookPath)
            .Should().BeOfType<EditorStartupResultBase<Gamebook.Editor.Workspace.MainWindow>.Ready>().Which;
        await using var editorHost = editorReplacement.ServiceProviderHost;
        var editorWindow = editorReplacement.Window!;
        await editorWindow.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
        var editor = editorWindow.DataContext.Should().BeOfType<Gamebook.Editor.Workspace.MainWindowViewModel>().Which;
        editorReplacement.ServiceProvider!.GetRequiredService<IFeatureDefinitionProvider>().Should().BeSameAs(initialEditorFlags);
        (await FeatureFlagCompositionFixture.IsMentionAliasesEnabledAsync(editorReplacement.ServiceProvider)).Should().Be(expectedEnabled);
        var savedEntry = editor.SearchResults.Should().ContainSingle(item => item.Id == opening.Id).Which;
        (await editor.SelectEntryAsync(savedEntry.Id, TestContext.Current.CancellationToken)).Should().BeTrue();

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
        await AssertPlaytestMentionOpensCharacterAsync(
            playtest,
            expectedEnabled ? "the captain" : "Mira",
            NameColor.FromRgb(12, 34, 56));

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
        var startup = composition.StartDefaultBook(directory.Path).Should().BeOfType<EditorStartupResultBase<Avalonia.Controls.Window>.Ready>().Which;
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

            var reopenedStartup = composition.OpenBook(editorWindowViewModel.DatabasePath)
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
            var replacement = composition.OpenBook(directory.SelectedBookPath).Should().BeOfType<EditorStartupResultBase<Gamebook.Editor.Workspace.MainWindow>.Ready>().Which;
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

    private static EnvironmentFeatureDefinitionProvider Capture(string setting) => new(
        [new FeatureFlagDefinition("EXAMPLE")],
        _ => setting);

    private static EnvironmentFeatureDefinitionProvider CaptureMentionAliases(string? setting) => new(
        [new FeatureFlagDefinition("CHARACTER_MENTION_ALIASES")],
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
}
