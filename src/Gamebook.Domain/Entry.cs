using System.Collections.Immutable;
using Gamebook.Domain.Guards;
using Gamebook.Domain.Ids;

namespace Gamebook.Domain;

public sealed partial record Entry
{
    public Entry(EntryId id, ImmutableArray<Paragraph> paragraphs, ImmutableArray<Choice> choices)
    {
        Id = id;
        Paragraphs = paragraphs;
        Choices = choices;
    }

    public EntryId Id
    {
        get;
        init
        {
            DomainGuards.ValidateEntryId(value, nameof(value));
            field = value;
        }
    }

    public ImmutableArray<Paragraph> Paragraphs
    {
        get;
        init
        {
            ValidateItems(value, nameof(value));
            field = value;
        }
    }

    public ImmutableArray<Choice> Choices
    {
        get;
        init
        {
            ValidateItems(value, nameof(value));
            field = value;
        }
    }

    public bool Equals(Entry? other)
    {
        return ReferenceEquals(this, other)
            || (other is not null
                && Id == other.Id
                && Paragraphs.AsSpan().SequenceEqual(other.Paragraphs.AsSpan())
                && Choices.AsSpan().SequenceEqual(other.Choices.AsSpan()));
    }

    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(Id);

        foreach (var paragraph in Paragraphs)
        {
            hash.Add(paragraph);
        }

        foreach (var choice in Choices)
        {
            hash.Add(choice);
        }

        return hash.ToHashCode();
    }

    private static void ValidateItems<T>(ImmutableArray<T> items, string paramName)
        where T : class
    {
        if (items.IsDefault)
        {
            throw new ArgumentException(ErrorMessage.CollectionMustNotBeDefault, paramName);
        }

        if (items.Any(item => item is null))
        {
            throw new ArgumentException(ErrorMessage.CollectionMustNotContainNullItems, paramName);
        }
    }
}
