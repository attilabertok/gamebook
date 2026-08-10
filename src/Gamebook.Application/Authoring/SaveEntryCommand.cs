namespace Gamebook.Application.Authoring;

public sealed record SaveChoiceCommand
{
    public SaveChoiceCommand(string text, EntryId? target)
    {
        Text = text;
        Target = target;
    }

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

public sealed record SaveEntryCommand
{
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
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = null!;

    public string Chapter
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = null!;

    public string Scene
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = null!;

    public string Code
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = null!;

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
