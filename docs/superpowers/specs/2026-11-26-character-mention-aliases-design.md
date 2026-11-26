# Character mention aliases design

## Status

Approved conversational design; implementation plan follows spec review and user review.

## Context

Gamebook currently recognizes character mentions in the form `@[Character name]`.
The parser is used by validation, reference indexing, text rendering, character
navigation, accessibility text, and character-reference renaming.

Authors need to display an alias while retaining a validated character
reference. The new syntax is:

```text
@[Character name](alias)
```

The bracketed text is always the character reference. The parenthesized text is
the rendered alias and may be any non-empty single-line text except `(` and
`)`. Leading and trailing whitespace are preserved. The scanner validates only
the syntax; existing authoring validation determines whether the referenced
character exists.
The existing syntax must remain unchanged.

## Goals

- Preserve all existing `@[Character name]` behavior.
- Parse aliased mentions consistently in every domain and UI consumer.
- Validate, resolve, navigate to, and colour the bracketed character name.
- Render the alias instead of the source syntax.
- Preserve aliases when a character is renamed.
- Keep escaped `@@[Character name]` literal behavior.
- Avoid persistence or schema changes; source content remains a string.

## Non-goals

- Nested or escaped parentheses in aliases.
- Multiline aliases.
- Markdown links unrelated to character mentions.
- Changes to character autocomplete, indexing strategy, or rename propagation
  beyond mention text.
- New behavior for malformed mention syntax.

## Design

### Domain scanner

Replace the current regular-expression-only tokenization with a single-pass
scanner in `Gamebook.Domain.CharacterMentionParser`. The scanner emits mention
occurrences and preserves enough source information for rendering and rename
operations.

Each occurrence contains:

- the syntactically parsed character reference text;
- the rendered text, which is the alias when present and otherwise the
  character reference;
- the source start index;
- the source length.

The scanner recognizes:

1. `@@[...]` as escaped literal text, never as a mention;
2. `@[Character name]` as a legacy mention;
3. `@[Character name](alias)` as an aliased mention.

The bracketed reference must be non-empty and use the existing bracket
constraints. An alias must contain at least one character, must not contain
`(`, `)`, carriage return, or newline, and terminates at the next `)`. Empty
aliases, aliases containing parentheses, unmatched parentheses, and
newline-containing aliases remain ordinary text rather than producing a
partial mention. Whether the reference names a character is decided by the
existing validation layer.

When a legacy-looking `@[Name]` is immediately followed by `(`, the scanner
attempts the alias form. A valid suffix makes it an aliased mention. An invalid
suffix leaves the complete candidate literal; it does not fall back to a
legacy mention for the bracket prefix. For example:

| Source | Result |
| --- | --- |
| `@[Name](alias)` | aliased mention |
| `@[Name]` | legacy mention |
| `@[Name]()` | literal text |
| `@[Name](alias` | literal text |
| `@[Name](a(b))` | literal text |
| `@[Name](a` + newline + `b)` | literal text |

An escaped `@@[Name](alias)` is never a mention. Rendering removes the escape
marker from the bracket token, as it does for existing escaped mentions, and
leaves the suffix literal: `@@[Name](alias)` renders as
`@[Name](alias)`.

`Find`, `RenderText`, and `Rename` all consume the same scanner. This prevents
validation, display, indexing, and rename behavior from drifting apart.

### Rendering and validation

Consumers continue to use the domain parser rather than parsing syntax
themselves:

- `GamebookValidation` validates the occurrence's character reference.
- `CharacterReferenceIndex` indexes the reference and uses the rendered alias
  in summaries.
- `CharacterTextRenderer` uses the reference for palette lookup, navigation,
  accessible naming, and validation identity, while displaying the rendered
  alias.

If the target character is unknown, the existing validation warning behavior is
retained. The alias remains readable as plain text without character styling.

### Rename behavior

Renaming rewrites only the bracketed character reference:

```text
@[Old name](Preferred alias) -> @[New name](Preferred alias)
```

Legacy mentions continue to be rewritten as before. Escaped literals and
mentions targeting other characters remain unchanged.

### Error handling

Malformed constructs are preserved as source text. The parser must not throw
for ordinary user-authored prose containing `@`, brackets, or parentheses.
Expected unknown-character failures continue through the existing validation
result path rather than exceptions.

## Testing and acceptance

### Domain tests

Extend `CharacterMentionParserTests` to cover:

- legacy mentions and multiword character names;
- aliased mentions and multiple mentions in one string;
- escaped `@@[...]`;
- rendered text for legacy and aliased forms;
- malformed, empty, and unmatched aliases;
- aliases containing parentheses or newlines;
- escaped aliased text;
- unknown targets and the exact literal fallback for malformed boundaries;
- occurrence positions and source lengths;
- rename that updates only the character reference and preserves the alias.

### Integration and UI tests

- Verify validation and reference indexing resolve only the bracketed target.
- Extend shared renderer tests so aliases receive the target character colour.
- Verify click/navigation and accessible text continue to identify the target
  character.
- Exercise the shared renderer paths used by reader, editor preview, and
  playtest.

### Acceptance criteria

- Existing mention tests pass unchanged or with only assertion extensions.
- `@[Character name]` renders and behaves exactly as before.
- `@[Character name](alias)` renders only `alias`, coloured and navigable as
  `Character name`.
- Unknown targets use the existing validation behavior.
- Rename preserves aliases.
- Escaped and malformed syntax remains literal.
- No persistence migration is required.

## Alternatives considered

### Extend the existing regular expression

This would be the smallest textual change, but optional suffix parsing,
malformed-input behavior, and rename/render source boundaries would make the
expression increasingly difficult to reason about and test.

### Parse aliases in each renderer

This avoids a domain change but duplicates grammar across validation, indexing,
reader, preview, and playtest. It risks inconsistent styling and navigation.

### Chosen: single-pass scanner

A scanner makes the grammar and malformed-input behavior explicit, keeps all
consumers on one parser, and leaves room for future syntax without adding
another complex regular expression. The scope remains limited to the agreed
simple alias form.
