namespace Gamebook.Domain.Foundation;

public readonly partial struct Result<T, TError>
{
    public static class ErrorMessage
    {
        public const string? ResultMustBeCreatedUsingSuccessOrFailure = "Result must be created using Success or Failure.";
    }
}
