namespace Gamebook.Domain;

public readonly struct Option<T>
{
    private readonly T _value = default!;
    private readonly bool _hasValue;

    private Option(T value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }

        _value = value;
        _hasValue = true;
    }

    public static Option<T> Some(T value) => new(value);

    public static Option<T> None() => default;

    public Option<TResult> Map<TResult>(Func<T, TResult> map)
    {
        ArgumentNullException.ThrowIfNull(map);

        return _hasValue ? Option<TResult>.Some(map(_value)) : Option<TResult>.None();
    }

    public Option<TResult> Bind<TResult>(Func<T, Option<TResult>> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);

        return _hasValue ? bind(_value) : Option<TResult>.None();
    }

    public TResult Match<TResult>(Func<T, TResult> onSome, Func<TResult> onNone)
    {
        ArgumentNullException.ThrowIfNull(onSome);
        ArgumentNullException.ThrowIfNull(onNone);

        return _hasValue ? onSome(_value) : onNone();
    }
}
