using System.ComponentModel;
using AutoFixture;
using AutoFixture.Kernel;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using FluentAssertions;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Desktop.Testing.Common.Editor.Dialogs;
using Gamebook.Desktop.Tests.Component.Logging;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Editor.Dialogs;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Workspace;
using Gamebook.UI.FeatureFlags;
using Gamebook.UI.Operations;
using Gamebook.UI.Windowing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.FeatureManagement;

namespace Gamebook.Desktop.Tests.Component.Editor.Workspace;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class EditorSaveWorkflowTests
{
    private static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(10);

    [AvaloniaFact]
    public async Task Save_and_new_saves_once_creates_a_fresh_draft_and_focuses_code()
    {
        var store = new FakeGamebookStore();
        await using var harness = await WindowHarness.CreateAsync(store);
        store.DelaySave();
        harness.Model.EntryEditor.Prose = "Updated prose.";
        var editingLockReleased = WaitForEditingLockReleaseAsync(harness.Model.EntryEditor);

        harness.Window.FindControl<Button>("SaveAndNewEntryButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await store.WaitForDelayedSaveToStartAsync(TestContext.Current.CancellationToken);
        store.ReleaseDelayedSave();
        await editingLockReleased.WaitAsync(TestContext.Current.CancellationToken);

        store.SavedEntries.Should().ContainSingle();
        harness.Model.EntryEditor.CurrentEntryId.Should().BeNull();
        harness.Model.EntryEditor.IsDirty.Should().BeFalse();
        harness.Model.EntryEditor.IsEditingEnabled.Should().BeTrue();
        FlushPostedUiWork(harness.Window);
        FindEntryControl<TextBox>(harness.Window, "CodeBox").IsFocused.Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task Validation_failure_keeps_the_draft_dirty_and_focuses_its_first_error()
    {
        var store = new FakeGamebookStore();
        await using var harness = await WindowHarness.CreateAsync(store);
        harness.Model.EntryEditor.NewEntry();
        harness.Model.EntryEditor.Prose = "Incomplete draft.";
        var editingLockReleased = WaitForEditingLockReleaseAsync(harness.Model.EntryEditor);

        harness.Window.FindControl<Button>("SaveEntryButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await editingLockReleased.WaitAsync(TestContext.Current.CancellationToken);

        harness.Model.EntryEditor.IsDirty.Should().BeTrue();
        harness.Model.EntryEditor.FieldErrors.Should().NotBeEmpty();
        var firstError = harness.Model.EntryEditor.FieldErrors[0];
        var expectedControl = firstError.FieldKey switch
        {
            "Act" => "ActBox",
            "Chapter" => "ChapterBox",
            "Scene" => "SceneBox",
            "Code" => "CodeBox",
            _ => "ProseBox",
        };
        FlushPostedUiWork(harness.Window);
        FindEntryControl<Control>(harness.Window, expectedControl).IsKeyboardFocusWithin.Should().BeTrue();
        store.SaveCallCount.Should().Be(0);
    }

    [AvaloniaFact]
    public async Task Save_failure_keeps_the_draft_dirty_and_focuses_the_fallback_error_field()
    {
        var store = new FakeGamebookStore
        {
            SaveResult = Result<Unit, EditorErrorBase>.Failure(new EditorDatabaseFailure("Database unavailable.")),
        };
        await using var harness = await WindowHarness.CreateAsync(store);
        harness.Model.EntryEditor.Prose = "Updated prose.";
        var editingLockReleased = WaitForEditingLockReleaseAsync(harness.Model.EntryEditor);

        harness.Window.FindControl<Button>("SaveEntryButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await editingLockReleased.WaitAsync(TestContext.Current.CancellationToken);

        harness.Model.EntryEditor.IsDirty.Should().BeTrue();
        harness.Model.EntryEditor.ErrorMessage.Should().Be("Database unavailable.");
        FlushPostedUiWork(harness.Window);
        FindEntryControl<TextBox>(harness.Window, "ProseBox").IsFocused.Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task Delayed_save_disables_editing_rejects_a_second_save_and_never_overlaps_persistence()
    {
        var store = new FakeGamebookStore();
        await using var harness = await WindowHarness.CreateAsync(store);
        store.DelaySave();
        harness.Model.EntryEditor.Prose = "Updated prose.";
        var editingLockReleased = WaitForEditingLockReleaseAsync(harness.Model.EntryEditor);

        var save = harness.Window.FindControl<Button>("SaveEntryButton")!;
        save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await store.WaitForDelayedSaveToStartAsync(TestContext.Current.CancellationToken);

        harness.Model.EntryEditor.IsEditingEnabled.Should().BeFalse();
        save.IsEnabled.Should().BeFalse();
        harness.Window.FindControl<Button>("SaveAndNewEntryButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        harness.Window.KeyPress(Key.S, RawInputModifiers.Control, PhysicalKey.S, null);
        store.SaveCallCount.Should().Be(1);
        store.MaximumConcurrentSaveCount.Should().Be(1);

        store.ReleaseDelayedSave();
        await editingLockReleased.WaitAsync(TestContext.Current.CancellationToken);
        harness.Model.EntryEditor.IsEditingEnabled.Should().BeTrue();
        store.SaveCallCount.Should().Be(1);
    }

    [AvaloniaFact]
    public async Task Ctrl_s_runs_a_real_save_with_the_explicit_operation_name()
    {
        var store = new FakeGamebookStore();
        var runnerLogger = new RecordingLogger<UiOperationRunner>();
        using var loggerFactory = LoggerFactory.Create(builder =>
            builder.SetMinimumLevel(LogLevel.Debug).AddProvider(new RunnerLogProvider(runnerLogger)));
        await using var harness = await WindowHarness.CreateAsync(store, loggerFactory);
        harness.Model.EntryEditor.Prose = "Updated prose.";
        var editingLockReleased = WaitForEditingLockReleaseAsync(harness.Model.EntryEditor);

        harness.Window.KeyPress(Key.S, RawInputModifiers.Control, PhysicalKey.S, null);
        await editingLockReleased.WaitAsync(TestContext.Current.CancellationToken);

        runnerLogger.Events
            .Any(log => log.Properties.TryGetValue("OperationName", out var value) && Equals(value, "SaveEntryAsync"))
            .Should()
            .BeTrue();
        store.SavedEntries.Should().ContainSingle();
    }

    [AvaloniaFact]
    public async Task Shutdown_waits_for_a_cancellation_resistant_save_then_runs_the_existing_save_and_new_follow_up()
    {
        var store = new FakeGamebookStore();
        await using var harness = await WindowHarness.CreateAsync(store);
        store.DelaySaveIgnoringCancellation();
        harness.Model.EntryEditor.Prose = "Updated prose.";

        harness.Window.FindControl<Button>("SaveAndNewEntryButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await store.WaitForDelayedSaveToStartAsync(TestContext.Current.CancellationToken);

        var shutdown = harness.Lifetime.ShutdownAsync();
        await store.WaitForDelayedSaveCancellationAsync(TestContext.Current.CancellationToken);
        shutdown.IsCompleted.Should().BeFalse();
        harness.Model.EntryEditor.IsEditingEnabled.Should().BeFalse();

        store.ReleaseDelayedSave();
        await shutdown.WaitAsync(TestContext.Current.CancellationToken);

        store.SavedEntries.Should().ContainSingle();
        harness.Model.EntryEditor.CurrentEntryId.Should().BeNull("the existing callback still performs save-and-new after the save completes");
        harness.Model.EntryEditor.IsEditingEnabled.Should().BeTrue();
        store.MaximumConcurrentSaveCount.Should().Be(1);
        FlushPostedUiWork(harness.Window);
        FindEntryControl<TextBox>(harness.Window, "CodeBox").IsFocused.Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task Shutdown_cancels_the_delayed_save_releases_editing_and_does_not_create_a_new_entry()
    {
        var store = new FakeGamebookStore();
        await using var harness = await WindowHarness.CreateAsync(store);
        store.DelaySave();
        var editor = harness.Model.EntryEditor;
        var originalEntryId = editor.CurrentEntryId;
        editor.Prose = "Unsaved prose.";
        var editingLockReleased = WaitForEditingLockReleaseAsync(editor);
        var saveAndNew = harness.Window.FindControl<Button>("SaveAndNewEntryButton")!;
        saveAndNew.Focus();

        try
        {
            saveAndNew.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await store.WaitForDelayedSaveToStartAsync(TestContext.Current.CancellationToken)
                .WaitAsync(OperationTimeout, TestContext.Current.CancellationToken);
            editor.IsEditingEnabled.Should().BeFalse();

            var shutdown = harness.Lifetime.ShutdownAsync();
            await store.WaitForDelayedSaveCancellationAsync(TestContext.Current.CancellationToken)
                .WaitAsync(OperationTimeout, TestContext.Current.CancellationToken);
            await shutdown.WaitAsync(OperationTimeout, TestContext.Current.CancellationToken);
            await editingLockReleased.WaitAsync(OperationTimeout, TestContext.Current.CancellationToken);

            editor.IsEditingEnabled.Should().BeTrue();
            editor.CurrentEntryId.Should().Be(originalEntryId);
            editor.Prose.Should().Be("Unsaved prose.");
            editor.IsDirty.Should().BeTrue();
            harness.Model.IsSaving.Should().BeFalse();
            store.SaveCallCount.Should().Be(1);
            FlushPostedUiWork(harness.Window);
            FindEntryControl<TextBox>(harness.Window, "CodeBox").IsFocused.Should().BeFalse();
        }
        finally
        {
            store.ReleaseDelayedSave();
        }
    }

    private static Task WaitForEditingLockReleaseAsync(EntryEditorViewModel editor)
    {
        var released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var observedLock = false;
        PropertyChangedEventHandler? handler = null;
        handler = (_, args) =>
        {
            if (args.PropertyName != nameof(editor.IsEditingEnabled))
            {
                return;
            }

            if (!editor.IsEditingEnabled)
            {
                observedLock = true;
            }
            else if (observedLock)
            {
                editor.PropertyChanged -= handler;
                released.TrySetResult();
            }
        };
        editor.PropertyChanged += handler;
        return released.Task;
    }

    private static void FlushPostedUiWork(Window window)
    {
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static T FindEntryControl<T>(Window window, string name)
        where T : Control =>
        window.FindControl<EntryEditorView>("EntryEditor")!.FindControl<T>(name)!;

    private sealed class WindowHarness : IAsyncDisposable
    {
        private readonly FluentTheme theme;

        private WindowHarness(MainWindowViewModel model, WindowOperationLifetime lifetime, FluentTheme theme, MainWindow window)
        {
            Model = model;
            Lifetime = lifetime;
            this.theme = theme;
            Window = window;
        }

        public MainWindowViewModel Model { get; }

        public WindowOperationLifetime Lifetime { get; }

        public MainWindow Window { get; }

        public static async Task<WindowHarness> CreateAsync(FakeGamebookStore store, ILoggerFactory? loggerFactory = null)
        {
            var fixture = new EditorFixture(store);
            var entry = fixture.Create<Entry>();
            store.Replace(entry);
            var featureManager = CreateChoiceLayoutFeatureManager();
            fixture.Inject(featureManager);
            var model = fixture.Create<MainWindowViewModel>();
            fixture.Inject(model);
            var lifetime = new WindowOperationLifetime();
            fixture.Inject<IWindowOperationLifetime>(lifetime);
            var dialogs = new RecordingDialogService();
            fixture.Inject<IDialogService>(dialogs);
            fixture.Inject(new UiOperationGuard(dialogs, loggerFactory));
            fixture.Inject<IEditorDraftConfirmationService>(fixture.Create<EditorDraftConfirmationService>());
            fixture.Customize<MainWindow>(composer => composer.FromFactory(new MethodInvoker(new GreedyConstructorQuery())).OmitAutoProperties());

            var theme = new FluentTheme();
            Avalonia.Application.Current!.Styles.Add(theme);
            var window = fixture.Create<MainWindow>();
            window.ConfigureFeatureManager(featureManager);
            window.Show();
            await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
            await model.SelectEntryAsync(entry.Id, TestContext.Current.CancellationToken);
            FlushPostedUiWork(window);
            return new WindowHarness(model, lifetime, theme, window);
        }

        public async ValueTask DisposeAsync()
        {
            if (Lifetime.IsShutdownRequested)
            {
                Window.Hide();
                await Lifetime.ShutdownAsync().WaitAsync(OperationTimeout);
            }
            else
            {
                Model.EntryEditor.NewEntry();
                Window.Close();
                await Lifetime.ShutdownAsync().WaitAsync(OperationTimeout);
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (Window.IsVisible)
                    {
                        Window.Close();
                    }
                });
            }

            Lifetime.Dispose();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }

        private static IVariantFeatureManager CreateChoiceLayoutFeatureManager()
        {
            var definitions = new EnvironmentFeatureDefinitionProvider([new("CHOICE_LAYOUT")], _ => "false");
            return new FeatureManager(definitions, new FeatureManagementOptions());
        }
    }

    private sealed class RunnerLogProvider(RecordingLogger<UiOperationRunner> logger) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) =>
            categoryName == typeof(UiOperationRunner).FullName ? logger : NullLogger.Instance;

        public void Dispose()
        {
        }
    }
}
