using Gamebook.Domain;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Gamebook.Infrastructure.Persistence.Entities;

namespace Gamebook.Infrastructure.Tests;

internal static class PersistenceTestData
{
    public static EntryEntity CreateEntryEntity(string act, string chapter, string scene, string code) =>
        new()
        {
            Act = act,
            Chapter = chapter,
            Scene = scene,
            Code = code,
        };

    public static EntryId CreateEntryId(string act, string chapter, string scene, string code) =>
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
