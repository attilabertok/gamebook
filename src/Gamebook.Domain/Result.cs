namespace Gamebook.Domain;

public readonly struct Result<T, TError>
{
    private readonly T _success = default!;
    private readonly TError _failure = default!;
    private readonly bool _isSuccess;
    private readonly bool _isInitialized;

    private Result(T success)
    {
        if (success is null)
        {
            throw new ArgumentNullException(nameof(success));
        }

        _success = success;
        _failure = default!;
        _isSuccess = true;
        _isInitialized = true;
    }

    private Result(TError failure)
    {
        if (failure is null)
        {
            throw new ArgumentNullException(nameof(failure));
        }

        _success = default!;
        _failure = failure;
        _isSuccess = false;
        _isInitialized = true;
    }

    public static Result<T, TError> Success(T value) => new(value);

    public static Result<T, TError> Failure(TError error) => new(error);

    public Result<TResult, TError> Map<TResult>(Func<T, TResult> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        EnsureInitialized();

        return _isSuccess
            ? Result<TResult, TError>.Success(map(_success))
            : Result<TResult, TError>.Failure(_failure);
    }

    public Result<TResult, TError> Bind<TResult>(Func<T, Result<TResult, TError>> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);
        EnsureInitialized();

        if (!_isSuccess)
        {
            return Result<TResult, TError>.Failure(_failure);
        }

        var result = bind(_success);
        result.EnsureInitialized();
        return result;
    }

    public TResult Match<TResult>(Func<T, TResult> onSuccess, Func<TError, TResult> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);
        EnsureInitialized();

        return _isSuccess ? onSuccess(_success) : onFailure(_failure);
    }

    private void EnsureInitialized()
    {
        if (!_isInitialized)
        {
            throw new InvalidOperationException("Result must be created using Success or Failure.");
        }
    }
}
