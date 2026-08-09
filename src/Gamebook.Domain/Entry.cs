using System.Collections.Immutable;

namespace Gamebook.Domain;

public sealed record Paragraph
{
    private string _text = null!;

    public Paragraph(string text)
    {
        Text = text;
    }

    public string Text
    {
        get => _text;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _text = value;
        }
    }
}

public sealed record Choice
{
    private string _text = null!;
    private EntryId _target;

    public Choice(string text, EntryId target)
    {
        Text = text;
        Target = target;
    }

    public string Text
    {
        get => _text;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _text = value;
        }
    }

    public EntryId Target
    {
        get => _target;
        init
        {
            DomainGuards.ValidateEntryId(value, nameof(value));
            _target = value;
        }
    }
}

public sealed record Entry
{
    private EntryId _id;
    private ImmutableArray<Paragraph> _paragraphs;
    private ImmutableArray<Choice> _choices;

    public Entry(EntryId id, ImmutableArray<Paragraph> paragraphs, ImmutableArray<Choice> choices)
    {
        Id = id;
        Paragraphs = paragraphs;
        Choices = choices;
    }

    public EntryId Id
    {
        get => _id;
        init
        {
            DomainGuards.ValidateEntryId(value, nameof(value));
            _id = value;
        }
    }

    public ImmutableArray<Paragraph> Paragraphs
    {
        get => _paragraphs;
        init
        {
            ValidateItems(value, nameof(value));
            _paragraphs = value;
        }
    }

    public ImmutableArray<Choice> Choices
    {
        get => _choices;
        init
        {
            ValidateItems(value, nameof(value));
            _choices = value;
        }
    }

    public bool Equals(Entry? other)
    {
        return ReferenceEquals(this, other)
            || other is not null
            && Id == other.Id
            && Paragraphs.AsSpan().SequenceEqual(other.Paragraphs.AsSpan())
            && Choices.AsSpan().SequenceEqual(other.Choices.AsSpan());
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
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
            throw new ArgumentException("Collection must not be default.", paramName);
        }

        if (items.Any(item => item is null))
        {
            throw new ArgumentException("Collection must not contain null items.", paramName);
        }
    }
}

file static class DomainGuards
{
    public static void ValidateEntryId(EntryId entryId, string paramName)
    {
        if (!entryId.IsInitialized)
        {
            throw new ArgumentException("EntryId must not be default.", paramName);
        }
    }
}
