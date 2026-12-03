using System.Diagnostics.CodeAnalysis;
using Gamebook.Domain.Foundation;

namespace Gamebook.Domain.Entries;

public sealed record Paragraph
{
    public Paragraph(string text)
    {
        Text = text;
    }

    public static Paragraph Empty { get; } = new(Environment.NewLine);

    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1513, Justification = WarningSuppression.Reason)]
    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1500, Justification = WarningSuppression.Reason)]
    public string Text
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = null!;
}
