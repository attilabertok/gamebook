using System.Collections.Immutable;
using Gamebook.Domain.Entries;

namespace Gamebook.Application.Tests.Unit.Authoring.Entries;

public partial class EntryDraftParserTests
{
    private static string[] ParagraphTexts(ImmutableArray<Paragraph> paragraphs) =>
        [.. paragraphs.Select(paragraph => paragraph.Text)];
}
