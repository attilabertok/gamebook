using System.Diagnostics.CodeAnalysis;
using Gamebook.Domain.Foundation;

namespace Gamebook.Domain.Entries;

public readonly partial record struct EntryCode
{
    public EntryCode(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Value = value;
        IsInitialized = true;
    }

    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1513, Justification = WarningSuppression.Reason)]
    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1500, Justification = WarningSuppression.Reason)]
    public string Value
    {
        get => IsInitialized
            ? field
            : throw new InvalidOperationException(ErrorMessage.EntryCodeMustBeConstructedBeforeUse);
    } = null!;

    internal bool IsInitialized { get; }
}
