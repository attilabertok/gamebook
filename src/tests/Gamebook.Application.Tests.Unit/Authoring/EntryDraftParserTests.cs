using System.Collections.Immutable;
using Gamebook.Domain;

namespace Gamebook.Application.Tests.Authoring;

public partial class EntryDraftParserTests
{
    protected static string[] ParagraphTexts(ImmutableArray<Paragraph> paragraphs) =>
        [.. paragraphs.Select(paragraph => paragraph.Text)];
}
