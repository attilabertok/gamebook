using FluentAssertions;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Xunit.Sdk;
using static Gamebook.Application.Testing.Common.Authoring.AuthoringTestData;

namespace Gamebook.Application.Tests.Component.Authoring;

public sealed partial class EditorAuthoringServiceTests
{
    public static TheoryData<ReaderErrorBase> StartStoreReaderErrors =>
    [
        new EntryNotFound(CreateEntryId("9Z")),
        new DatabaseFailure("start-store failed")
    ];

    private static CharacterName CreateName(string value) =>
        CharacterName.Create(value).Match(static name => name, static error => throw new XunitException(error.Message));

    private static void AssertOptionSome(Option<EntryId> option, EntryId expected)
    {
        var value = option.Match(
            onSome: static entryId => entryId,
            onNone: static () => throw new XunitException("Expected a selected start entry."));

        value.Should().Be(expected);
    }

    private static void AssertMappedReaderError(ReaderErrorBase readerError, EditorErrorBase editorError)
    {
        switch (readerError)
        {
            case EntryNotFound notFound:
                var missing = editorError.Should().BeOfType<EntryDoesNotExist>().Which;
                missing.Id.Should().Be(notFound.Id);
                break;

            case DatabaseFailure failure:
                var databaseFailure = editorError.Should().BeOfType<EditorDatabaseFailure>().Which;
                databaseFailure.Message.Should().Be(failure.Message);
                break;

            default:
                throw new XunitException($"Unhandled reader error {readerError.GetType().Name}.");
        }
    }

    private static T AssertSuccess<T>(Result<T, EditorErrorBase> result) =>
        result.Match(
            onSuccess: static value => value,
            onFailure: error => throw new XunitException($"Expected success but got {error}."));

    private static EditorErrorBase AssertFailure<T>(Result<T, EditorErrorBase> result) =>
        result.Match(
            onSuccess: static _ => throw new XunitException("Expected failure."),
            onFailure: static error => error);
}
