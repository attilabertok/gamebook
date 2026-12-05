using System.Diagnostics.CodeAnalysis;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;

namespace Gamebook.Application.Authoring.Entries;

public sealed record SaveEntryCommand
{
    public SaveEntryCommand(
        EntryDraftIdentity identity,
        string text,
        ImmutableArray<SaveChoiceCommand> choices)
    {
        Identity = identity;
        Text = text;
        Choices = choices;
    }

    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1513, Justification = WarningSuppression.Reason)]
    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1500, Justification = WarningSuppression.Reason)]
    public EntryDraftIdentity Identity
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = null!;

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

    public ImmutableArray<SaveChoiceCommand> Choices
    {
        get;
        init
        {
            ValidateItems(value, nameof(value));
            field = value;
        }
    }

    public ImmutableArray<Paragraph>? Paragraphs
    {
        get;
        init
        {
            if (value is { } paragraphs)
            {
                ValidateItems(paragraphs, nameof(Paragraphs));
            }

            field = value;
        }
    }

    private static void ValidateItems<T>(ImmutableArray<T> items, string paramName)
        where T : class
    {
        if (items.IsDefault)
        {
            throw new ArgumentException("Collection must not be default.", paramName);
        }

        if (items.Any(item => item is null))
        {
            throw new ArgumentException("Collection must not contain null items.", paramName);
        }
    }
}
