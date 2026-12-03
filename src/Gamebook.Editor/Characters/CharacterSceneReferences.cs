using System.Collections.Immutable;

namespace Gamebook.Editor.Characters;

public sealed record CharacterSceneReferences(string Path, ImmutableArray<CharacterEntryReferences> Entries);
