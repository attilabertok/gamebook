namespace Gamebook.Domain.Foundation;

public readonly struct Option<T>
{
    private readonly T value = default!;
    private readonly bool hasValue;

    private Option(T value)
    {
        if (value is null)
        {
            throw new ArgumentNullException(nameof(value));
        }

        this.value = value;
        hasValue = true;
    }

    public static Option<T> Some(T value) => new(value);

    public static Option<T> None() => default;

    public Option<TResult> Map<TResult>(Func<T, TResult> map)
    {
        ArgumentNullException.ThrowIfNull(map);

        return hasValue ? Option<TResult>.Some(map(value)) : Option<TResult>.None();
    }

    public Option<TResult> Bind<TResult>(Func<T, Option<TResult>> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);

        return hasValue ? bind(value) : Option<TResult>.None();
    }

    public TResult Match<TResult>(Func<T, TResult> onSome, Func<TResult> onNone)
    {
        ArgumentNullException.ThrowIfNull(onSome);
        ArgumentNullException.ThrowIfNull(onNone);

        return hasValue ? onSome(value) : onNone();
    }
}
