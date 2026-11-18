# Font Awesome UI Validation

## Scope

Font Awesome Free 6 is supplied by `Optris.Icons.Avalonia.FontAwesome` 12.0.7, compatible with the existing Avalonia 12.1.1 dependency. Only `Gamebook.UI` references the package. `IconSymbol`/`IconNames` centralize the mapping; `SymbolIcon` and `IconLabel` own vector presentation.

| Presentation | Controls |
| --- | --- |
| Icon only, named button and tooltip | Reader/editor/playtest Back and Forward; choice Move up, Move down and Remove |
| Icon with visible label | Open book, Restart story, New entry, Save entry, Delete entry, Preview entry, Playtest, Mention character, Refresh references |
| Text retained | Story choices; combined actions; chapter/scene creation; confirmations and recovery copy |

Icons inherit text size and theme foreground without fixed dimensions. They are decorative, nonfocusable and ignore pointer input. Their enclosing buttons retain commands, handlers and explicit accessible names. Attribution is configured for build/publish copying; both application build-output copies match the source. No runtime network request or installed icon font is needed.

## Verification

- Initial missing shared-icon API reproduced by compiling the regression first.
- All named vectors resolve in light/dark; geometry scales proportionally with inherited font size and foreground follows the parent. The original square-bounds assumption was corrected to preserve glyph proportions.
- Actual Space-key input moves/removes choices; accessible button names and tooltips remain readable.
- Eight icon/responsive-layout cases passed. Three icon resource/keyboard cases passed.
- Six older delete/preview workflow tests required selector updates from string content to accessible action names; their behavior assertions remain intact.
- The bounded legacy-artifact verifier rebuilt successfully and passed **538 tests**: Domain 74, Application 60, Infrastructure 91, Desktop 313. Peak private memory was **115 MB per owned process**, below the 512 MB limit; command budget was 180 seconds. The two existing `DatabaseFilePickerTests` nullable warnings remain; no new attributable warning remains.
- The complete native reader/editor probe passed at 96 DPI (100%), system dark appearance, with requested reader sizes 960×640 and 640×480. Navigation, restart/cancel, book switching/cancel/rejection, editor draft/save, preview/playtest, character navigation/colour refresh and missing-target recovery all passed. Icon-only button names remained discoverable through Windows UI Automation. Screenshots were inspected for glyph rendering, inherited colour and disabled navigation states. Peak private memory was **208 MB per owned process**.

Native [report and screenshots](superpowers/validation/2026-11-18-fontawesome-ui/evidence.json) include the [reader toolbar](superpowers/validation/2026-11-18-fontawesome-ui/reader-opening-colours.png), [editor toolbar](superpowers/validation/2026-11-18-fontawesome-ui/editor-selected-entry.png), and [playtest toolbar](superpowers/validation/2026-11-18-fontawesome-ui/editor-playtest-colours.png). Only generated books and isolated app copies were used; OS settings and clipboard were unchanged.

## Review and limits

Fresh read-only code review found no Critical/Important issue. Its minor suggestion about default-theme foreground coverage was incorporated alongside custom-foreground inheritance. Actual screen-reader speech and additional native DPI/theme settings remain human acceptance; automated metadata/rendering checks do not certify them.

See [shared icon usage](shared-ui-architecture.md) and [attribution](../THIRD-PARTY-NOTICES.md). Existing dirty work and `AGENTS.md` are preserved; no staging/commit is included.
