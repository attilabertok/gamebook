using System.Collections.Immutable;
using Gamebook.Domain;

namespace Gamebook.Application.Tests.Unit.Authoring;

public partial class EntryDraftParserTests
{
    private static string[] ParagraphTexts(ImmutableArray<Paragraph> paragraphs) =>
        [.. paragraphs.Select(paragraph => paragraph.Text)];
}
