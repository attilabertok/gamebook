using System.Diagnostics.CodeAnalysis;
using Gamebook.Domain.Foundation;

namespace Gamebook.Domain;

public sealed record Paragraph
{
    public static Paragraph Empty = new(Environment.NewLine);

    public Paragraph(string text)
    {
        Text = text;
    }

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
