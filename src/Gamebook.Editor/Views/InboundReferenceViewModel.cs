using Gamebook.Application.Authoring.Entries;
using Gamebook.Domain.Ids;

namespace Gamebook.Editor.Views;

public sealed record InboundReferenceViewModel(EntryReference Reference)
{
    public EntryId SourceEntryId => Reference.SourceEntryId;

    public string SourceEntryDisplayText => SourceEntryId.FormatForDisplay();

    public string ChoiceText => Reference.ChoiceText;
}
