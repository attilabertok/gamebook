using System.Collections.Immutable;

namespace Gamebook.Editor.ViewModels;

public sealed record CharacterSceneReferences(string Path, ImmutableArray<CharacterEntryReferences> Entries);
