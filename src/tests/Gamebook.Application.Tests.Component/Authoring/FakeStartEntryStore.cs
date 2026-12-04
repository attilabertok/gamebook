using Gamebook.Application.StartingEntry;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Application.Tests.Component.Authoring;

internal sealed class FakeStartEntryStore(List<string>? operationLog = null) : IGamebookStartEntryStore
{
    private readonly List<string>? operationLog = operationLog;
    private Result<Option<EntryId>, ReaderErrorBase> loadResult =
        Result<Option<EntryId>, ReaderErrorBase>.Success(Option<EntryId>.None());

    private Result<Option<EntryId>, ReaderErrorBase>? saveFailure;

    public int LoadCallCount { get; private set; }

    public List<Option<EntryId>> SaveRequests { get; } = [];

    public List<CancellationToken> LoadCancellationTokens { get; } = [];

    public FakeStartEntryStore WithLoadedStart(Option<EntryId> startEntryId)
    {
        loadResult = Result<Option<EntryId>, ReaderErrorBase>.Success(startEntryId);
        return this;
    }

    public FakeStartEntryStore WithLoadFailure(ReaderErrorBase error)
    {
        loadResult = Result<Option<EntryId>, ReaderErrorBase>.Failure(error);
        return this;
    }

    public FakeStartEntryStore WithSaveFailure(ReaderErrorBase error)
    {
        saveFailure = Result<Option<EntryId>, ReaderErrorBase>.Failure(error);
        return this;
    }

    public Task<Result<Option<EntryId>, ReaderErrorBase>> LoadStartEntry(CancellationToken cancellationToken = default)
    {
        LoadCallCount++;
        LoadCancellationTokens.Add(cancellationToken);
        operationLog?.Add("load-start");
        return Task.FromResult(loadResult);
    }

    public Task<Result<Option<EntryId>, ReaderErrorBase>> SaveStartEntry(Option<EntryId> startEntryId, CancellationToken cancellationToken = default)
    {
        SaveRequests.Add(startEntryId);
        operationLog?.Add($"save-start:{FormatOption(startEntryId)}");

        if (saveFailure is { } failure)
        {
            return Task.FromResult(failure);
        }

        loadResult = Result<Option<EntryId>, ReaderErrorBase>.Success(startEntryId);
        return Task.FromResult(Result<Option<EntryId>, ReaderErrorBase>.Success(startEntryId));
    }

    private static string FormatOption(Option<EntryId> startEntryId) =>
        startEntryId.Match(
            onSome: entryId => $"{entryId.Act.Value}/{entryId.Chapter.Value}/{entryId.Scene.Value}/{entryId.Code.Value}",
            onNone: static () => "<none>");
}
