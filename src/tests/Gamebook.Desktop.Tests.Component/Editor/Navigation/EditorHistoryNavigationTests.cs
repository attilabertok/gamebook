using AutoFixture;
using Avalonia.Controls;
using FluentAssertions;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Navigation;
using Gamebook.Editor.Workspace;

namespace Gamebook.Desktop.Tests.Component.Editor.Navigation;

public sealed class EditorHistoryNavigationTests
{
    [Fact]
    public async Task First_navigation_records_the_open_source_so_back_can_return_to_it()
    {
        var fixture = CreateFixture();
        var source = fixture.Create<Entry>();
        var target = fixture.Create<Entry>();
        fixture.Store.Replace(source, target);
        var model = fixture.Create<MainWindowViewModel>();
        var navigation = fixture.Create<EditorNavigationService>();
        await model.SelectEntryAsync(source.Id, TestContext.Current.CancellationToken);

        var context = new EditorNavigationContext(model.SelectEntryAsync, model.SaveAsync, null);

        (await navigation.NavigateToAsync(target.Id, context, TestContext.Current.CancellationToken)).Should().BeTrue();

        navigation.CanGoBack.Should().BeTrue();
        (await navigation.GoBackAsync(context, TestContext.Current.CancellationToken)).Should().BeTrue();
        model.SelectedEntryId.Should().Be(source.Id);
        navigation.CanGoForward.Should().BeTrue();
    }

    [Fact]
    public async Task Saving_a_new_draft_during_navigation_records_its_newly_assigned_identity()
    {
        var fixture = CreateFixture();
        var source = fixture.Create<Entry>();
        var target = fixture.Create<Entry>();
        fixture.Store.Replace(target);
        var model = fixture.Create<MainWindowViewModel>();
        var navigation = fixture.Create<EditorNavigationService>();
        model.NewEntry(EntryCreationContext.From(source.Id));
        model.EntryEditor.Code = source.Id.Code.Value;
        model.EntryEditor.Prose = source.Paragraphs.Single().Text;

        var context = new EditorNavigationContext(model.SelectEntryAsync, model.SaveAsync, null);

        (await navigation.NavigateToAsync(target.Id, context, TestContext.Current.CancellationToken)).Should().BeTrue();

        navigation.CanGoBack.Should().BeTrue();
        (await navigation.GoBackAsync(context, TestContext.Current.CancellationToken)).Should().BeTrue();
        model.SelectedEntryId.Should().Be(source.Id);
        model.EntryEditor.Prose.Should().Be(source.Paragraphs.Single().Text);
    }

    private static EditorFixture CreateFixture()
    {
        var fixture = new EditorFixture();
        fixture.Inject<IEditorDraftConfirmationService>(new SaveDraftDecision());
        return fixture;
    }

    private sealed class SaveDraftDecision : IEditorDraftConfirmationService
    {
        public Task<bool> ConfirmDiscardDraftAsync(Window? owner, CancellationToken cancellationToken = default) => Task.FromResult(false);

        public Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(Window? owner, CancellationToken cancellationToken = default) =>
            Task.FromResult(UnsavedChangesDecision.Save);
    }
}
