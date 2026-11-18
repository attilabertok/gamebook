using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Domain.Messages;

public sealed record EntryLoaded(Result<Entry, ReaderError> Result) : ReaderMessage;
