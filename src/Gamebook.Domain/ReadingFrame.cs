using System.Collections.Immutable;

namespace Gamebook.Domain;

public sealed record ReadingFrame
{
    private ImmutableArray<Entry> _trail;

    public ReadingFrame(ImmutableArray<Entry> trail)
    {
        Trail = trail;
    }

    public static ReadingFrame Empty { get; } = new(ImmutableArray<Entry>.Empty);

    public ImmutableArray<Entry> Trail
    {
        get => _trail;
        init
        {
            ValidateTrail(value, nameof(value));
            _trail = value;
        }
    }

    public ImmutableArray<Paragraph> Transcript =>
        Trail.SelectMany(entry => entry.Paragraphs).ToImmutableArray();

    public ImmutableArray<Choice> CurrentChoices =>
        Trail.IsEmpty ? ImmutableArray<Choice>.Empty : Trail[^1].Choices;

    public ReadingFrame Append(Entry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        return new ReadingFrame(Trail.Add(entry));
    }

    public bool Equals(ReadingFrame? other)
    {
        return ReferenceEquals(this, other)
            || other is not null
            && Trail.AsSpan().SequenceEqual(other.Trail.AsSpan());
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();

        foreach (var entry in Trail)
        {
            hash.Add(entry);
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
