using AutoFixture;
using AutoFixture.Kernel;
using Gamebook.Application.Reading;
using Gamebook.Application.StartingEntry;
using Gamebook.Desktop.Dialogs;
using Gamebook.Desktop.Navigation;
using Gamebook.Desktop.Reading;
using Gamebook.Desktop.Testing.Common.Dialogs;
using Gamebook.Desktop.Testing.Common.Navigation;
using Gamebook.Desktop.Testing.Common.StartingEntry;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Infrastructure.BookPreferences.RecentBooks;
using Gamebook.Testing.Common;
using Gamebook.UI.Dialogs;
using Gamebook.UI.Operations;
using Gamebook.UI.Windowing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Desktop.Testing.Common.Reading;

internal sealed class ReaderFixture : GamebookFixture, IDisposable
{
    public ReaderFixture(params Entry[] entries)
    {
        Source = new FakeEntrySource(entries);
        Store = new FakeStartEntryStore(Option<EntryId>.None());
        var fixture = (IFixture)this;
        fixture.Inject<IEntrySource>(Source);
        fixture.Inject<IGamebookStartEntryStore>(Store);
        fixture.Inject<ICharacterSource>(new FakeCharacterSource());
        fixture.Inject<ILogger<MainWindowViewModel>>(NullLogger<MainWindowViewModel>.Instance);
        fixture.Inject<IBusyStateCapabilityFactory>(new BusyStateCapabilityFactory(NullLoggerFactory.Instance));
        fixture.Inject<IWindowOperationLifetime>(Lifetime);
        fixture.Inject<IErrorDialogService>(new FakeErrorDialogService(Errors));
        fixture.Inject<IRestartConfirmationService>(new FakeRestartConfirmationService(ConfirmationResult.Cancelled, RestartEvents));
        fixture.Inject<IWindowFactory>(new WindowFactory());
        fixture.Inject<IDialogHost>(new DialogHost());
        fixture.Inject<Func<CancellationToken, Task<ConfirmationResult>>>(_ => Task.FromResult(ConfirmationResult.Cancelled));
        fixture.Inject<RecentBookHistory>(null!);
        fixture.Inject<Func<string?, CancellationToken, Task<Option<string>>>>((_, _) => Task.FromResult(Option<string>.None()));
        fixture.Inject<Func<string, CancellationToken, Task>>((_, _) => Task.CompletedTask);
        fixture.Customize<MainWindowViewModel>(composer => composer.OmitAutoProperties());
    }

    public FakeEntrySource Source { get; }

    public FakeStartEntryStore Store { get; }

    public WindowOperationLifetime Lifetime { get; } = new();

    public List<string> Errors { get; } = [];

    public List<string> RestartEvents { get; } = [];

    public MainWindow CreateWindow()
    {
        var fixture = (IFixture)this;
        fixture.Freeze<MainWindowViewModel>();
        fixture.Customize<MainWindow>(composer => composer.FromFactory(new MethodInvoker(new GreedyConstructorQuery())).OmitAutoProperties());
        return fixture.Create<MainWindow>();
    }

    public void Dispose() => Lifetime.Dispose();
}
