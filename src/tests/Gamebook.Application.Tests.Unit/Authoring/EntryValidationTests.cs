using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain;
using Gamebook.Domain.Foundation;
using Xunit.Sdk;
using static Gamebook.Application.Tests.Authoring.AuthoringTestData;

namespace Gamebook.Application.Tests.Authoring;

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

    protected static Entry AssertSuccess(Result<Entry, EditorError> result) =>
        result.Match(
            onSuccess: static entry => entry,
            onFailure: error => throw new XunitException($"Expected success but got {error}."));

    protected static InvalidEntryDraft AssertFailure(Result<Entry, EditorError> result) =>
        result.Match(
            onSuccess: static _ => throw new XunitException("Expected validation failure."),
            onFailure: error => error.Should().BeOfType<InvalidEntryDraft>().Which);
}
