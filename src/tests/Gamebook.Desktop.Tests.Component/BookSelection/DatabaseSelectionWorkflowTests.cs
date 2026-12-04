using AutoFixture;
using FluentAssertions;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Domain.Entries;
using Gamebook.Editor.BookSelection;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Navigation;
using Gamebook.Editor.Workspace;

namespace Gamebook.Desktop.Tests.Component.BookSelection;

public sealed partial class DatabaseSelectionWorkflowTests
{
    [Theory]
    [InlineData(UnsavedChangesDecision.Save, 1)]
    [InlineData(UnsavedChangesDecision.Discard, 0)]
    public async Task Database_replacement_authorization_honors_the_draft_decision(UnsavedChangesDecision decision, int expectedWrites)
    {
        var fixture = new EditorFixture();
        var viewModel = fixture.Create<MainWindowViewModel>();
        var draft = fixture.Create<Entry>();
        var confirmation = new ReplacementConfirmation(decision);
        var navigation = new EditorNavigationService(viewModel.EntryEditor, confirmation);
        var authorization = new EditorDatabaseReplacementCloseAuthorization(
            navigation,
            new EditorDraftContext(viewModel.SaveAsync, null));
        viewModel.NewEntry(EntryCreationContext.From(draft.Id));
        viewModel.EntryEditor.Code = draft.Id.Code.Value;
        viewModel.EntryEditor.Prose = draft.Paragraphs.Single().Text;

        (await authorization.AuthorizeAsync(TestContext.Current.CancellationToken)).Should().BeTrue();
        authorization.IsAuthorized.Should().BeTrue();
        confirmation.Calls.Should().Be(1);
        fixture.Store.SavedEntries.Should().HaveCount(expectedWrites);

        authorization.Revoke();

        authorization.IsAuthorized.Should().BeFalse();
    }

    private sealed class ReplacementConfirmation(params UnsavedChangesDecision[] decisions)
        : IEditorDraftConfirmationService
    {
        private readonly Queue<UnsavedChangesDecision> decisions = new(decisions);

        public int Calls { get; private set; }

        public Task<bool> ConfirmDiscardDraftAsync(Avalonia.Controls.Window? owner, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(
            Avalonia.Controls.Window? owner,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(decisions.Dequeue());
        }
    }
}
