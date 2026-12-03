using Gamebook.Domain;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Gamebook.Infrastructure.Persistence.Entities;

namespace Gamebook.Infrastructure.Tests.Component;

internal static class PersistenceTestData
{
    public static EntryEntity CreateEntryEntity(EntryId id) =>
        new()
        {
            Act = id.Act.Value,
            Chapter = id.Chapter.Value,
            Scene = id.Scene.Value,
            Code = id.Code.Value,
        };

    public static EntryId CreateEntryId(string code, string act = "Act 1", string chapter = "Chapter 1", string scene = "Scene 1") =>
        new(new ActId(act), new ChapterId(chapter), new SceneId(scene), new EntryCode(code));

    public static T UnwrapSuccess<T>(Result<T, ReaderError> result) =>
        result.Match(
            onSuccess: static value => value,
            onFailure: error => throw new Xunit.Sdk.XunitException($"Expected success but received {error.GetType().Name}."));

    public static TError UnwrapFailure<T, TError>(Result<T, TError> result) =>
        result.Match(
            onSuccess: _ => throw new Xunit.Sdk.XunitException("Expected failure but received success."),
            onFailure: error => error);

    public static EntryId? UnwrapEntryIdOption(Option<EntryId> option) =>
        option.Match<EntryId?>(
            onSome: static value => value,
            onNone: static () => null);
}
