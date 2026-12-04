using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Domain.Reading.Messages;

public sealed record EntryLoaded(Result<Entry, ReaderErrorBase> Result) : ReaderMessageBase;
