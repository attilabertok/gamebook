using AutoFixture;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Application.StartingEntry;
using Gamebook.Desktop.Testing.Common.Editor.Dialogs;
using Gamebook.Desktop.Testing.Common.Editor.StartingEntry;
using Gamebook.Domain.Characters;
using Gamebook.Editor.BookSelection;
using Gamebook.Editor.Characters;
using Gamebook.Editor.Dialogs;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Playtesting;
using Gamebook.Editor.Workspace;
using Gamebook.Infrastructure.BookPreferences.RecentBooks;
using Gamebook.Testing.Common;

namespace Gamebook.Desktop.Testing.Common.Editor;

internal sealed class EditorFixture : GamebookFixture
{
    public EditorFixture(
        FakeGamebookStore? store = null,
        IDialogService? dialogs = null,
        MentionSyntax mentionSyntax = MentionSyntax.Legacy)
    {
        Store = store ?? new FakeGamebookStore();
        var fixture = (IFixture)this;
        fixture.Inject<RecentBookHistory>(null!);
        fixture.Register(() => EditorDatabaseSelectionWorkflow.CreateWindowFactory(new(), new(), fixture.Create<RecentBookHistory>()));
        fixture.Inject(Store);
        fixture.Inject<IGamebookStore>(Store);
        var startEntryStore = new FakeStartEntryStore();
        fixture.Inject<IGamebookStartEntryStore>(startEntryStore);
        var authoringService = new EditorAuthoringService(Store, startEntryStore, mentionSyntax);
        fixture.Inject<EditorAuthoringService>(authoringService);
        fixture.Inject<IDialogService>(dialogs ?? new RecordingDialogService());
        fixture.Register<IEntryWriter>(() => fixture.Create<LoggingEntryWriter>());
        fixture.Customize<EntryEditorViewModel>(composer => composer.OmitAutoProperties());
        fixture.Customize<CharactersViewModel>(composer => composer.OmitAutoProperties());
        fixture.Customize<MainWindowViewModel>(composer => composer.OmitAutoProperties());
        fixture.Customize<PlaytestViewModel>(composer => composer.OmitAutoProperties());
        fixture.Freeze<EntryEditorViewModel>();
        fixture.Freeze<CharactersViewModel>();
    }

    public FakeGamebookStore Store { get; }
}
