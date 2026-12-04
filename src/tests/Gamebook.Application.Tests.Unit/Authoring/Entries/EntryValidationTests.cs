using FluentAssertions;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Xunit.Sdk;
using static Gamebook.Application.Testing.Common.Authoring.AuthoringTestData;

namespace Gamebook.Application.Tests.Unit.Authoring.Entries;

public partial class EntryValidationTests
{
    public static TheoryData<SaveEntryCommand, string> BlankMetadataCommands =>
        new()
        {
            { CreateCommand(act: " "), "Act" },
            { CreateCommand(chapter: "\t"), "Chapter" },
            { CreateCommand(scene: "  "), "Scene" },
            { CreateCommand(code: " "), "Code" },
        };

    private static Entry AssertSuccess(Result<Entry, EditorErrorBase> result) =>
        result.Match(
            onSuccess: static entry => entry,
            onFailure: error => throw new XunitException($"Expected success but got {error}."));

    private static InvalidEntryDraft AssertFailure(Result<Entry, EditorErrorBase> result) =>
        result.Match(
            onSuccess: static _ => throw new XunitException("Expected validation failure."),
            onFailure: error => error.Should().BeOfType<InvalidEntryDraft>().Which);
}
