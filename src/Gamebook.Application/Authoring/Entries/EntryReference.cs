using System.Diagnostics.CodeAnalysis;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;

namespace Gamebook.Application.Authoring.Entries;

public sealed record EntryReference
{
    public EntryReference(EntryId sourceEntryId, string choiceText)
    {
        SourceEntryId = sourceEntryId;
        ChoiceText = choiceText;
    }

    public EntryId SourceEntryId
    {
        get;
        init
        {
            EntryReferenceGuards.ValidateEntryId(value, nameof(value));
            field = value;
        }
    }

    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1513, Justification = WarningSuppression.Reason)]
    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1500, Justification = WarningSuppression.Reason)]
    public string ChoiceText
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = null!;
}
