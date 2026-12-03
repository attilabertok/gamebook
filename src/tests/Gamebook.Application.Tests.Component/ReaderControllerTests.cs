using Gamebook.Domain;
using Gamebook.Domain.Ids;

namespace Gamebook.Application.Tests.Component;

public sealed partial class ReaderControllerTests
{
    private static Entry CreateEntry(string code, string[] paragraphs, params string[] targetCodes)
    {
        var id = CreateEntryId(code);

        return new Entry(
            id,
            [.. paragraphs.Select(text => new Paragraph(text))],
            [
                .. targetCodes
                    .Select(targetCode => new Choice($"Choose {targetCode}", CreateEntryId(targetCode)))
            ]);
    }

    private static EntryId CreateEntryId(string code) =>
        new(new ActId("1"), new ChapterId("1"), new SceneId("1"), new EntryCode(code));
}
