using AutoFixture;
using FluentAssertions;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Startup;
using Gamebook.Editor.Workspace;
using Gamebook.Testing.Common;
using Microsoft.Extensions.DependencyInjection;

namespace Gamebook.Desktop.Tests.Component.Editor.Workspace;

public sealed class EditorSessionStatusTests
{
    [Fact]
    public async Task Composition_exposes_the_actual_database_identity()
    {
        var fixture = new GamebookFixture();
        var path = Path.Combine(Path.GetTempPath(), $"{fixture.Create<EntryCode>().Value}.db");
        await using var services = await EditorComposition.CreateServiceProviderForDatabaseAsync(path);
        var model = services.GetRequiredService<MainWindowViewModel>();

        model.DatabasePath.Should().Be(Path.GetFullPath(path));
        model.WindowTitle.Should().Be($"{Path.GetFileName(path)} — Gamebook Editor");
    }

    [Fact]
    public void Status_is_a_pure_projection_of_save_feedback_and_dirty_state()
    {
        SaveFeedback.Idle.Display(DraftState.Clean).Should().Be("No unsaved changes");
        SaveFeedback.Saved.Display(DraftState.Unsaved).Should().Be("Unsaved changes");
        SaveFeedback.Saving.Display(DraftState.Unsaved).Should().Be("Saving…");
        SaveFeedback.Saved.Display(DraftState.Clean).Should().Be("Saved");
        SaveFeedback.Idle.Display(DraftState.Unsaved).Should().Be("Unsaved changes");
    }

    [Fact]
    public async Task Saving_exposes_progress_and_only_success_marks_saved()
    {
        var store = new FakeGamebookStore();
        var model = CreateModel(store);
        PrepareDraft(model.EntryEditor);
        model.CanSave.Should().BeTrue();
        store.DelaySave();
        var save = model.SaveAsync(TestContext.Current.CancellationToken);
        await store.WaitForDelayedSaveToStartAsync(TestContext.Current.CancellationToken);
        model.SaveStatusText.Should().Be("Saving…");
        model.CanSave.Should().BeFalse();
        store.ReleaseDelayedSave();

        (await save).Should().BeTrue();
        model.SaveStatusText.Should().Be("Saved");
        model.CanSave.Should().BeFalse();
        model.EntryEditor.Prose = new GamebookFixture().Data.Lorem.Paragraph();
        model.SaveStatusText.Should().Be("Unsaved changes");
        model.CanSave.Should().BeTrue();
    }

    [Fact]
    public async Task A_failed_save_cannot_put_errors_on_a_different_entry()
    {
        var fixture = new GamebookFixture();
        var first = fixture.Create<Entry>();
        var second = fixture.Create<Entry>();
        var store = new FakeGamebookStore(first, second)
        {
            SaveResult = Result<Unit, EditorErrorBase>.Failure(new EditorDatabaseFailure(fixture.Data.Lorem.Sentence())),
        };
        var model = new EditorFixture(store).Create<MainWindowViewModel>();
        await model.SelectEntryAsync(first.Id, TestContext.Current.CancellationToken);
        model.EntryEditor.Prose = fixture.Create<Paragraph>().Text;
        store.DelaySave();
        var save = model.SaveAsync(TestContext.Current.CancellationToken);
        await store.WaitForDelayedSaveToStartAsync(TestContext.Current.CancellationToken);
        await model.SelectEntryAsync(second.Id, TestContext.Current.CancellationToken);
        store.ReleaseDelayedSave();

        (await save).Should().BeFalse();

        model.EntryEditor.ErrorMessage.Should().BeEmpty();
        model.SelectedEntryId.Should().Be(second.Id);
    }

    [Fact]
    public async Task A_cancelled_save_retains_the_draft_and_clears_progress()
    {
        var fixture = new EditorFixture();
        var model = fixture.Create<MainWindowViewModel>();
        PrepareDraft(model.EntryEditor);
        fixture.Store.DelaySave();
        using var cancellation = new CancellationTokenSource();
        var save = model.SaveAsync(cancellation.Token);
        await fixture.Store.WaitForDelayedSaveToStartAsync(TestContext.Current.CancellationToken);

        cancellation.Cancel();

        await FluentActions.Awaiting(() => save).Should().ThrowAsync<OperationCanceledException>();
        model.IsSaving.Should().BeFalse();
        model.EntryEditor.IsDirty.Should().BeTrue();
        model.SaveStatusText.Should().Be("Unsaved changes");
    }

    [Fact]
    public async Task Invalid_draft_never_displays_saved()
    {
        var model = CreateModel(new FakeGamebookStore());
        model.EntryEditor.Prose = new GamebookFixture().Create<Paragraph>().Text;

        (await model.SaveAsync(TestContext.Current.CancellationToken)).Should().BeFalse();

        model.EntryEditor.IsDirty.Should().BeTrue();
        model.SaveStatusText.Should().Be("Unsaved changes");
        model.IsSaving.Should().BeFalse();
    }

    private static MainWindowViewModel CreateModel(FakeGamebookStore store)
    {
        return new EditorFixture(store).Create<MainWindowViewModel>();
    }

    private static void PrepareDraft(EntryEditorViewModel editor)
    {
        var entry = new GamebookFixture().Create<Entry>();
        editor.Act = entry.Id.Act.Value;
        editor.Chapter = entry.Id.Chapter.Value;
        editor.Scene = entry.Id.Scene.Value;
        editor.Code = entry.Id.Code.Value;
        editor.Prose = entry.Paragraphs[0].Text;
    }
}
