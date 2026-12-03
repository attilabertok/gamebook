using Gamebook.Application.Authoring.Entries;
using Gamebook.Domain.Entries;

namespace Gamebook.Editor.Entries;

public sealed record InboundReferenceViewModel(EntryReference Reference)
{
    public EntryId SourceEntryId => Reference.SourceEntryId;

    public string SourceEntryDisplayText => SourceEntryId.FormatForDisplay();

    public string ChoiceText => Reference.ChoiceText;
}
