using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;

namespace Gamebook.Application.Authoring.BookValidation;

public static class GamebookValidation
{
    public static ImmutableHashSet<EntryId> ReachableFrom(
        EntryId startEntryId,
        ImmutableDictionary<EntryId, Entry> entries)
    {
        GamebookValidationGuards.ValidateEntryId(startEntryId, nameof(startEntryId));
        ArgumentNullException.ThrowIfNull(entries);

        if (!entries.ContainsKey(startEntryId))
        {
            return ImmutableHashSet<EntryId>.Empty;
        }

        var visited = new HashSet<EntryId>();
        var remaining = new Stack<EntryId>();
        remaining.Push(startEntryId);

        while (remaining.Count > 0)
        {
            var currentId = remaining.Pop();

            if (!visited.Add(currentId))
            {
                continue;
            }

            foreach (var choice in entries[currentId].Choices.Where(choice => entries.ContainsKey(choice.Target) && !visited.Contains(choice.Target)))
            {
                remaining.Push(choice.Target);
            }
        }

        return [.. visited];
    }

    public static ImmutableArray<ValidationIssue> Validate(
        EntryId startEntryId,
        ImmutableArray<Entry> entries,
        ImmutableArray<Character> characters = default,
        MentionSyntax syntax = MentionSyntax.Legacy)
    {
        GamebookValidationGuards.ValidateEntryId(startEntryId, nameof(startEntryId));
        GamebookValidationGuards.ValidateEntries(entries, nameof(entries));

        var knownSpeakers = (characters.IsDefault ? [] : characters)
            .Select(character => character.Name.Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var entryMap = entries.ToImmutableDictionary(entry => entry.Id);
        var reachable = ReachableFrom(startEntryId, entryMap);
        var inboundReferences = BuildInboundReferenceSet(entryMap);
        var issues = ImmutableArray.CreateBuilder<ValidationIssue>();

        AddEntryLocalIssues(entryMap, knownSpeakers, issues, syntax);
        AddGraphIssues(startEntryId, entryMap, reachable, inboundReferences, issues);

        return issues.ToImmutable();
    }

    private static void AddEntryLocalIssues(
        ImmutableDictionary<EntryId, Entry> entryMap,
        HashSet<string> knownSpeakers,
        ImmutableArray<ValidationIssue>.Builder issues,
        MentionSyntax syntax)
    {
        foreach (var entry in OrderEntries(entryMap.Values))
        {
            AddInvalidChoiceIssues(entry, entryMap, issues);
            AddUnknownSpeakerIssues(entry, knownSpeakers, issues, syntax);

            if (entry.Paragraphs.IsEmpty)
            {
                issues.Add(new ValidationIssue(
                    ValidationSeverity.Warning,
                    "empty-entry",
                    $"Entry {FormatEntryId(entry.Id)} has no paragraphs.",
                    entry.Id));
            }

            if (entry.Choices.IsEmpty)
            {
                issues.Add(new ValidationIssue(
                    ValidationSeverity.Info,
                    "ending",
                    $"Entry {FormatEntryId(entry.Id)} has no choices.",
                    entry.Id));
            }
        }
    }

    private static void AddGraphIssues(
        EntryId startEntryId,
        ImmutableDictionary<EntryId, Entry> entryMap,
        ImmutableHashSet<EntryId> reachable,
        ImmutableHashSet<EntryId> inboundReferences,
        ImmutableArray<ValidationIssue>.Builder issues)
    {
        foreach (var entry in OrderEntries(entryMap.Values))
        {
            if (!reachable.Contains(entry.Id))
            {
                issues.Add(new ValidationIssue(
                    ValidationSeverity.Warning,
                    "unreachable-entry",
                    $"Entry {FormatEntryId(entry.Id)} cannot be reached from the configured start {FormatEntryId(startEntryId)}.",
                    entry.Id));
            }

            if (entry.Id != startEntryId && !inboundReferences.Contains(entry.Id))
            {
                issues.Add(new ValidationIssue(
                    ValidationSeverity.Warning,
                    "no-inbound-reference",
                    $"Entry {FormatEntryId(entry.Id)} has no inbound references.",
                    entry.Id));
            }
        }
    }

    private static void AddUnknownSpeakerIssues(
        Entry entry,
        HashSet<string> knownSpeakers,
        ImmutableArray<ValidationIssue>.Builder issues,
        MentionSyntax syntax)
    {
        var reported = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var name in entry.Paragraphs.SelectMany(paragraph => CharacterMentionParser.Find(paragraph.Text, syntax)).Select(mention => mention.Name).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!knownSpeakers.Contains(name))
            {
                issues.Add(new ValidationIssue(
                    ValidationSeverity.Warning,
                    "unknown-character-mention",
                    $"Entry {FormatEntryId(entry.Id)} mentions '{name}', which is not a defined character.",
                    entry.Id));
            }
        }

        foreach (var speaker in entry.Paragraphs.SelectMany(paragraph => SpeakerTagParser.SpeakerNames(paragraph.Text)))
        {
            if (!knownSpeakers.Contains(speaker) && reported.Add(speaker))
            {
                issues.Add(new ValidationIssue(
                    ValidationSeverity.Warning,
                    "unknown-speaker",
                    $"Entry {FormatEntryId(entry.Id)} has lines spoken by [{speaker}], which is not a defined character.",
                    entry.Id));
            }
        }
    }

    private static void AddInvalidChoiceIssues(
        Entry entry,
        ImmutableDictionary<EntryId, Entry> entryMap,
        ImmutableArray<ValidationIssue>.Builder issues)
    {
        for (var index = 0; index < entry.Choices.Length; index++)
        {
            var choice = entry.Choices[index];

            if (string.IsNullOrWhiteSpace(choice.Text))
            {
                issues.Add(new ValidationIssue(
                    ValidationSeverity.Error,
                    "invalid-choice",
                    $"Choice {index + 1} in entry {FormatEntryId(entry.Id)} must have text.",
                    entry.Id));
            }

            if (!entryMap.ContainsKey(choice.Target))
            {
                issues.Add(new ValidationIssue(
                    ValidationSeverity.Error,
                    "broken-target",
                    $"Choice {index + 1} in entry {FormatEntryId(entry.Id)} targets missing entry {FormatEntryId(choice.Target)}.",
                    entry.Id));
            }
        }
    }

    private static ImmutableHashSet<EntryId> BuildInboundReferenceSet(
        ImmutableDictionary<EntryId, Entry> entryMap)
    {
        var inbound = new HashSet<EntryId>();

        foreach (var entry in entryMap.Values)
        {
            foreach (var choice in entry.Choices.Where(choice => entryMap.ContainsKey(choice.Target)))
            {
                inbound.Add(choice.Target);
            }
        }

        return [.. inbound];
    }

    private static IEnumerable<Entry> OrderEntries(IEnumerable<Entry> entries) =>
        entries
            .OrderBy(entry => entry.Id.Act.Value, StringComparer.Ordinal)
            .ThenBy(entry => entry.Id.Chapter.Value, StringComparer.Ordinal)
            .ThenBy(entry => entry.Id.Scene.Value, StringComparer.Ordinal)
            .ThenBy(entry => entry.Id.Code.Value, StringComparer.Ordinal);

    private static string FormatEntryId(EntryId entryId) =>
        $"{entryId.Act.Value}/{entryId.Chapter.Value}/{entryId.Scene.Value}/{entryId.Code.Value}";
}
