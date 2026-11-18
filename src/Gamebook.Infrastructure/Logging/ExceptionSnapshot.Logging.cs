using System.Diagnostics;

namespace Gamebook.Infrastructure.Logging;

internal sealed class ExceptionSnapshot : Exception
{
    private readonly string type;
    private readonly string frames;
    private readonly IReadOnlyList<ExceptionSnapshot> causes;

    private ExceptionSnapshot(Exception exception)
        : base(exception.GetType().FullName)
    {
        type = exception.GetType().FullName ?? exception.GetType().Name;
        frames = new StackTrace(exception, false).ToString();
        causes = exception is AggregateException aggregate
            ? [.. aggregate.InnerExceptions.Select(Create)]
            : exception.InnerException is { } inner ? [Create(inner)] : [];
    }

    public override string? StackTrace => frames;

    public static ExceptionSnapshot Create(Exception exception) => new(exception);

    public override string ToString() => string.Join(Environment.NewLine, new[] { type, frames }.Concat(causes.Select(cause => cause.ToString())));
}
