using System.Collections.Immutable;

namespace Gamebook.Domain;

public sealed record ReadingFrame
{
    public ReadingFrame(ImmutableArray<Entry> trail, ImmutableArray<Choice> selections = default)
    {
        Trail = trail;
        Selections = selections.IsDefault ? ImmutableArray<Choice>.Empty : selections;
    }

    // Selections[i] is the choice taken at Trail[i] to reach Trail[i + 1].
    public ImmutableArray<Choice> Selections { get; }

    public ImmutableArray<TranscriptItem> Story
    {
        get
        {
            var items = ImmutableArray.CreateBuilder<TranscriptItem>();

            for (var i = 0; i < Trail.Length; i++)
            {
                items.AddRange(Trail[i].Paragraphs.Select(paragraph => new TranscriptItem(paragraph.Text, false)));
                items.Add(new TranscriptItem(Paragraph.Empty.Text, false));

                if (i < Selections.Length)
                {
                    items.Add(new TranscriptItem(Selections[i].Text, true));
                }
            }

            return items.ToImmutable();
        }
    }

    public static ReadingFrame Empty { get; } = new(ImmutableArray<Entry>.Empty);

    public ImmutableArray<Entry> Trail
    {
        get;
        init
        {
            ValidateTrail(value, nameof(value));
            field = value;
        }
    }

    public ImmutableArray<Paragraph> Transcript =>
        [.. Trail.SelectMany(entry => entry.Paragraphs)];

    public ImmutableArray<Choice> CurrentChoices =>
        Trail.IsEmpty ? ImmutableArray<Choice>.Empty : Trail[^1].Choices;

    public ReadingFrame Append(Entry entry, Choice selection)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(selection);

        return new ReadingFrame(Trail.Add(entry), Selections.Add(selection));
    }

    public bool Equals(ReadingFrame? other)
    {
        return ReferenceEquals(this, other)
            || (other is not null
                && Trail.AsSpan().SequenceEqual(other.Trail.AsSpan())
                && Selections.AsSpan().SequenceEqual(other.Selections.AsSpan()));
    }

    public override int GetHashCode()
    {
        HashCode hash = default;

        foreach (var entry in Trail)
        {
            hash.Add(entry);
        }

        foreach (var selection in Selections)
        {
            hash.Add(selection);
        }

        return hash.ToHashCode();
    }

    private static void ValidateTrail(ImmutableArray<Entry> trail, string paramName)
    {
        if (trail.IsDefault)
        {
            throw new ArgumentException("Trail must not be default.", paramName);
        }

        if (trail.Any(entry => entry is null))
        {
            throw new ArgumentException("Trail must not contain null entries.", paramName);
        }
    }
}
