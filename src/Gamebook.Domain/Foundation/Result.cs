namespace Gamebook.Domain.Foundation;

public readonly partial struct Result<T, TError>
{
    private readonly T success = default!;
    private readonly TError failure = default!;
    private readonly bool isSuccess;
    private readonly bool isInitialized;

    private Result(T success)
    {
        if (success is null)
        {
            throw new ArgumentNullException(nameof(success));
        }

        this.success = success;
        failure = default!;
        isSuccess = true;
        isInitialized = true;
    }

    private Result(TError failure)
    {
        if (failure is null)
        {
            throw new ArgumentNullException(nameof(failure));
        }

        success = default!;
        this.failure = failure;
        isSuccess = false;
        isInitialized = true;
    }

    public static Result<T, TError> Success(T value) => new(value);

    public static Result<T, TError> Failure(TError error) => new(error);

    public Result<TResult, TError> Map<TResult>(Func<T, TResult> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        EnsureInitialized();

        return isSuccess
            ? Result<TResult, TError>.Success(map(success))
            : Result<TResult, TError>.Failure(failure);
    }

    public Result<TResult, TError> Bind<TResult>(Func<T, Result<TResult, TError>> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);
        EnsureInitialized();

        if (!isSuccess)
        {
            return Result<TResult, TError>.Failure(failure);
        }

        var result = bind(success);
        result.EnsureInitialized();
        return result;
    }

    public TResult Match<TResult>(Func<T, TResult> onSuccess, Func<TError, TResult> onFailure)
    {
        ArgumentNullException.ThrowIfNull(onSuccess);
        ArgumentNullException.ThrowIfNull(onFailure);
        EnsureInitialized();

        return isSuccess ? onSuccess(success) : onFailure(failure);
    }

    private void EnsureInitialized()
    {
        if (!isInitialized)
        {
            throw new InvalidOperationException(ErrorMessage.ResultMustBeCreatedUsingSuccessOrFailure);
        }
    }
}
