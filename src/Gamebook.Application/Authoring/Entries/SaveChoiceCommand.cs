using System.Diagnostics.CodeAnalysis;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;

namespace Gamebook.Application.Authoring.Entries;

public sealed record SaveChoiceCommand
{
    public SaveChoiceCommand(string text, EntryId? target)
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

    public EntryId? Target { get; init; }
}
