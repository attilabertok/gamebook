using AutoFixture;
using Gamebook.Application;
using Gamebook.Application.Authoring;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;
using Gamebook.Infrastructure.Persistence;
using GameBook.Testing.Common;

namespace Gamebook.Desktop.Tests.Editor;

internal sealed class EditorFixture : GamebookFixture
{
    public EditorFixture(FakeGamebookStore? store = null, IDialogService? dialogs = null)
    {
        Store = store ?? new FakeGamebookStore();
        var fixture = (IFixture)this;
        fixture.Inject<RecentBookHistory>(null!);
        fixture.Register(() => Gamebook.Editor.EditorDatabaseSelectionWorkflow.CreateWindowFactory(new(), new(), fixture.Create<RecentBookHistory>()));
        fixture.Inject(Store);
        fixture.Inject<IGamebookStore>(Store);
        fixture.Inject<IGamebookStartEntryStore>(new FakeStartEntryStore());
        fixture.Inject<IDialogService>(dialogs ?? new CharactersViewModelTests.RecordingDialogService());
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
