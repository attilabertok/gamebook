# Button Placement and Order UX Review

Reviewed 2026-11-18 against reader/editor/shared-dialog source and the [native Font Awesome screenshots](superpowers/validation/2026-11-18-fontawesome-ui/evidence.json). B01–B06 have now been implemented on `feat/button-placement`; the original findings below describe the review baseline. Error likelihood and task frequency remain design judgments, not usability-study results.

## Prioritized findings

| ID | Priority | Current evidence | Recommended change |
| --- | --- | --- | --- |
| B01 | High | Shared confirmation sets the affirmative button `IsDefault=true`, including irreversible Delete. The discard-only draft prompt also defaults to Discard. Existing generic dialog tests explicitly expect Enter to confirm. | Default to Cancel for deletion, discarding and restarting; retain useful affirmative defaults for safe Start/Save actions. Keep Escape/close-X safe. Treat keyboard defaults separately from left/right order. |
| B02 | Medium | Editor has ten equally presented commands in one wrapping row. Delete sits between Save and new entry and Preview. The 960×640 native screenshot puts Delete on the first row and Preview/Playtest on the second. | Group navigation, creation, saving and inspection. Keep Save beside Save and new entry. Move Delete to an entry-actions overflow/context menu. Keep related pairs together when wrapping; preserve creation shortcuts/context menus. |
| B03 | Medium | Playtest puts Back, Forward, Restart, Edit this entry and Close together at the top, without group spacing. Preview already places Close in a bottom-right footer. | Keep navigation at the top; separate Restart playtest. Put Edit this entry and Close in a consistent footer, with Close at the right. |
| B04 | Medium | Target picker mixes Select and Create placeholder in one footer, while placeholder fields are in another section. Select remains the default action. The footer uses a horizontal nonwrapping StackPanel. | Place Create and use placeholder beside/below its fields. Reserve the footer for Select target and Cancel. Make Enter follow the active flow or require explicit creation; verify no existing target is selected accidentally. Let action rows wrap or stack. |
| B05 | Low | Reader places Restart story directly after Forward and before Open book, with the same spacing throughout. | Keep Back/Forward together, then Open book; isolate Restart story as a less frequent session-reset action. Preserve its visible label and confirmation. |
| B06 | Low | Delete character appears immediately below Apply/Revert colour, inside the same detail stack. Its label correctly identifies the character, but its position associates it with colour editing. | Move Delete character into a character-level action menu or separated detail section. Keep Apply/Revert local to colour editing. |

Sources: B01 is in `Gamebook.UI/Dialogs/ConfirmationDialog.cs`, `Editor/Views/DraftDecisionDialog.cs` and `Editor/Services/DialogService.cs`; B02 in editor `MainWindow.axaml`; B03 in `PlaytestDialog.cs`; B04 in `TargetPickerDialog.axaml`/its view model; B05 in reader `MainWindow.axaml`; B06 in `CharactersView.axaml`.

## Recommended command arrangement

Editor: `Back / Forward` → `New entry + creation variants` → `Save / Save and new entry` → `Preview / Playtest` → `More entry actions`.

Use spacing or separators between groups. Keep Save as the primary authoring action; New entry remains one click. A New entry split button could hold chapter/scene variants when space is tight, but adds a click to those workflows. Retaining an explicit creation group is also reasonable; assess authoring frequency before hiding those commands.

Reader: `Back / Forward` → `Open book` → separated `Restart story`.

Existing local arrangements worth retaining: Rename beside the name field; Add beside the new-character input; Apply/Revert beside colour editing; choice target/navigation/reordering/removal within its own row; and story choices following the relevant text in authored order.

## Dialog convention

Custom dialogs consistently put Cancel first and the primary action last. That is internally coherent, but differs from Microsoft's Windows ordering: primary action, secondary action, Cancel/Close. For this Windows-targeted application, prefer `Save / Discard / Cancel`, `Start reading / Cancel`, and `Delete / Cancel`, with **Cancel still the keyboard default for destructive prompts**. This is a lower-priority platform-consistency change, not evidence that either left/right arrangement is universally wrong. See [Windows button ordering](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/buttons) and [dialog button roles](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/dialogs-and-flyouts/dialogs). Microsoft's [archived command-button guidance](https://learn.microsoft.com/en-us/windows/win32/uxguide/ctrl-command-buttons) explicitly advises safe defaults for destructive actions.

## Follow-up acceptance

1. Cover destructive Enter, Escape, close-X and deliberate confirmation; preserve unsaved-draft and restart semantics. Use a named default-action enum and keep business policy in the applications.
2. Check 320×240, 640×480 and 960×640 layouts: content sizing, meaningful wrapping/overflow, reachable actions and stable group order. Target-picker narrow-width behavior is a source-identified risk awaiting runtime reproduction.
3. Verify Tab/Shift+Tab follows visual order, groups add no focus stops, accessible names/tooltips and existing shortcuts survive, and disabled actions stay discoverable.
4. Repeat save/save-and-new, new chapter/scene, preview/playtest return, target selection/creation and reader restart/cancellation. Existing test counts certify behavior already covered; they do not establish that this proposed layout is better for users.

## Implementation

| Finding | Result |
| --- | --- |
| B01 | Applications choose `ConfirmationDefaultAction.Cancel` for deletion/restart. Cancel receives initial focus. Discard-only prompts default to Cancel; Save remains the default when available. Confirmation, draft, scope and reader-start dialogs put primary/secondary actions before Cancel. |
| B02 | Separate wrapping history, creation, saving and inspection groups; Delete entry is under **Entry actions**. A viewport limits commands to half the available workspace in very small windows, leaving room for the editor and revealing commands through scrolling or keyboard focus. |
| B03 | Playtest history and Restart playtest stay at the top. Edit this entry and Close form a wrapping footer, with Close last. Long location/error text scrolls with the story. |
| B04 | **Create and use placeholder** sits below its fields. **Select target / Cancel** occupy the footer. Both flows require explicit activation, so Enter in placeholder fields cannot select an existing entry. Fields and actions wrap; the body scrolls and the target list remains viewport-bounded. |
| B05 | Reader Back/Forward and Open book form one group; Restart story is separated. Existing commands, shortcuts and confirmation remain in place. |
| B06 | Character deletion has a separated **Character actions** section. Apply/Revert remain local to colour editing. |

## Verification evidence

`dotnet build Gamebook.slnx --no-restore --verbosity quiet --disable-build-servers` succeeded. The final bounded solution run passed **575 tests**: 74 domain, 60 application, 91 infrastructure and 350 desktop, with no skipped tests. The last build reported only the two existing nullable warnings in `DatabaseFilePickerTests.cs`. [Verification metadata](superpowers/validation/2026-11-18-button-placement/verification.json) records commands and result locations.

The [implementation plan](superpowers/plans/2026-11-18-button-placement.md) tracks scope. Thirty-one focused headless cases cover true 320×240, 640×480 and 960×640 client sizes, toolbar overflow, positive editor space, Tab/Shift+Tab, existing/new deletion-menu states, long Playtest metadata, explicit target creation/selection, and Enter/Escape/close cancellation.

The [native probe evidence](superpowers/validation/2026-11-18-button-placement/evidence.json) records 16 successful reader/editor checkpoints using isolated books. [Editor toolbar](superpowers/validation/2026-11-18-button-placement/editor-selected-entry.png) and [Playtest footer](superpowers/validation/2026-11-18-button-placement/editor-playtest-colours.png) screenshots were inspected. Native journeys cover save/draft protection, preview/playtest, character navigation and delete cancellation, reader history/restart, book switching and recovery. Peak private memory per owned native process was 211 MB; copies were removed after the apps closed.

Native evidence uses the current desktop theme at 96 DPI. The smallest viewports and target-picker flows were checked headlessly; native checks at other DPI/theme settings and screen-reader usability remain unverified. Builds use the installed .NET 11 preview SDK targeting .NET 10; this run does not establish .NET 10 SDK compatibility.
