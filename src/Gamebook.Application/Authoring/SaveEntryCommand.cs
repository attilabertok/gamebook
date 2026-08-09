using System.Collections.Immutable;
using Gamebook.Domain;

namespace Gamebook.Application.Authoring;

public sealed record SaveChoiceCommand
{
    private string _text = null!;

    public SaveChoiceCommand(string text, EntryId? target)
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

    public EntryId? Target { get; init; }
}

public sealed record SaveEntryCommand
{
    private string _act = null!;
    private string _chapter = null!;
    private string _scene = null!;
    private string _code = null!;
    private string _text = null!;
    private ImmutableArray<SaveChoiceCommand> _choices;

    public SaveEntryCommand(
        string act,
        string chapter,
        string scene,
        string code,
        string text,
        ImmutableArray<SaveChoiceCommand> choices)
    {
        Act = act;
        Chapter = chapter;
        Scene = scene;
        Code = code;
        Text = text;
        Choices = choices;
    }

    public string Act
    {
        get => _act;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _act = value;
        }
    }

    public string Chapter
    {
        get => _chapter;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _chapter = value;
        }
    }

    public string Scene
    {
        get => _scene;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _scene = value;
        }
    }

    public string Code
    {
        get => _code;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _code = value;
        }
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

    public ImmutableArray<SaveChoiceCommand> Choices
    {
        get => _choices;
        init
        {
            ValidateItems(value, nameof(value));
            _choices = value;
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
