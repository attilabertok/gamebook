using System.Collections.Immutable;
using Gamebook.Domain;

namespace Gamebook.Application.Authoring;

public static class EntryDraftParser
{
    public static ImmutableArray<Paragraph> ParseParagraphs(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var normalized = NormalizeLineEndings(text);
        var builder = ImmutableArray.CreateBuilder<Paragraph>();
        var currentLines = new List<string>();

        foreach (var line in normalized.Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                AddParagraphIfNeeded(currentLines, builder);
                continue;
            }

            currentLines.Add(line);
        }

        AddParagraphIfNeeded(currentLines, builder);

        return builder.ToImmutable();
    }

    public static string FormatParagraphs(ImmutableArray<Paragraph> paragraphs)
    {
        ValidateParagraphs(paragraphs, nameof(paragraphs));

        return string.Join(
            "\n\n",
            paragraphs.Select(paragraph => NormalizeLineEndings(paragraph.Text)));
    }

    private static void AddParagraphIfNeeded(
        List<string> currentLines,
        ImmutableArray<Paragraph>.Builder builder)
    {
        if (currentLines.Count == 0)
        {
            return;
        }

        builder.Add(new Paragraph(string.Join('\n', currentLines)));
        currentLines.Clear();
    }

    private static string NormalizeLineEndings(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');

    private static void ValidateParagraphs(ImmutableArray<Paragraph> paragraphs, string paramName)
    {
        if (paragraphs.IsDefault)
        {
            throw new ArgumentException("Collection must not be default.", paramName);
        }

        if (paragraphs.Any(paragraph => paragraph is null))
        {
            throw new ArgumentException("Collection must not contain null items.", paramName);
        }
    }
}
