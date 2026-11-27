using System.Collections.Immutable;
using Gamebook.Application.Authoring;

namespace Gamebook.Editor.ViewModels;

public static class CharacterReferencesViewModel
{
    public static ImmutableArray<CharacterSceneReferences> Group(IEnumerable<CharacterReference> references) =>
        [.. references.GroupBy(reference => (reference.EntryId.Act, reference.EntryId.Chapter, reference.EntryId.Scene))
            .OrderBy(group => $"{group.Key.Act.Value} / {group.Key.Chapter.Value} / {group.Key.Scene.Value}", StringComparer.Ordinal)
            .Select(scene => new CharacterSceneReferences(
                $"{scene.Key.Act.Value} / {scene.Key.Chapter.Value} / {scene.Key.Scene.Value}",
                [.. scene.GroupBy(reference => reference.EntryId)
                    .OrderBy(group => group.Key.Code.Value, StringComparer.Ordinal)
                    .Select(entry => new CharacterEntryReferences(
                        entry.Key,
                        string.Join(", ", entry.Select(reference => reference.Kind == CharacterReferenceKind.Speaker ? "Speaking" : "Mentioned").Distinct()),
                        entry.First().Excerpt))]))];

    internal static string Summarize(ImmutableArray<CharacterSceneReferences> scenes)
    {
        var entryCount = scenes.Sum(scene => scene.Entries.Length);
        var sceneLabel = scenes.Length == 1 ? "scene" : "scenes";
        var entryLabel = entryCount == 1 ? "entry" : "entries";
        return $"{scenes.Length} {sceneLabel} · {entryCount} {entryLabel}";
    }
}
