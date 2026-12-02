using Gamebook.Domain.Ids;

namespace Gamebook.Application.Tests.Authoring;

public sealed record DeleteEntryRequest(
    EntryId Id,
    CancellationToken CancellationToken);
