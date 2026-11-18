using System.Diagnostics.CodeAnalysis;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Guards;
using Gamebook.Domain.Ids;

namespace Gamebook.Domain;

public sealed record Choice
{
    public Choice(string text, EntryId target)
    {
        Text = text;
        Target = target;
    }

    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1513, Justification = WarningSuppression.Reason)]
    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1500, Justification = WarningSuppression.Reason)]
    public string Text
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = null!;

    public EntryId Target
    {
        get;
        init
        {
            DomainGuards.ValidateEntryId(value, nameof(value));
            field = value;
        }
    }
}
