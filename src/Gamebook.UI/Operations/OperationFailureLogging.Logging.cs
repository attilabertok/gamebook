using System.Runtime.CompilerServices;

namespace Gamebook.UI.Operations;

public static class OperationFailureLogging
{
    private static readonly ConditionalWeakTable<Exception, ExpectedFailure> ExpectedFailures = new();

    public static TException MarkExpected<TException>(TException exception, string failureKind)
        where TException : Exception
    {
        _ = ExpectedFailures.GetValue(exception, _ => new ExpectedFailure(failureKind));
        return exception;
    }

    internal static string? Describe(Exception exception) =>
        ExpectedFailures.TryGetValue(exception, out var failure) ? failure.Kind : null;

    private sealed record ExpectedFailure(string Kind);
}
