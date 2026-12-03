using Gamebook.Domain.Ids;

namespace Gamebook.Application.Tests.Component.Authoring;

public sealed record DeleteEntryRequest(
    EntryId Id,
    CancellationToken CancellationToken);
