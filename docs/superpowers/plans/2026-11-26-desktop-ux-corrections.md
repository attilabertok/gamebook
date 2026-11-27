# Desktop UX Corrections Implementation Plan

Implement the four GBB-003 work items in the existing Avalonia applications. [Approved design](../specs/2026-11-26-desktop-ux-corrections.md)

1. **Reader startup.** In the reader main window, return to an empty reading area when Cancel, Escape or the dialog close control dismisses the starting-entry picker. Keep File, Ctrl+O and a retry action available. Exercise dismissal and retry through the window and verify the saved entry does not change.
2. **Window sizing.** Reproduce the native maximize issue on both main windows. Adjust their shared sizing policy so the initial working-area limit permits a full maximize and the original dimensions return on restore. Preserve dialog constraints. Cover scaling in sizing tests and check native window bounds.
3. **Entry workspace.** Move Validate into Actions and order File as New, Open, Recent. In the editor main window, keep navigation and creation at the top, move entry commands to a scrollable footer, stretch the tree and combine the status fields on one line. Keep existing click handlers and draft prompts. In EntryEditorView, regroup each choice and replace the permanent prose tip with a modeless help window. Check actual button order, command reachability, keyboard focus and help lifetime at small and wide sizes.
4. **Characters.** Match the entry sidebar width, split Properties and References, and move the colour preview above Apply and Revert. Track visited character names within the active book. Test backward and forward traversal, a new branch, rename, delete, cancelled colour confirmation and switching tabs. Retain entry navigation from References.

Run the desktop regressions under the bounded runner, then build and run the full solution. Record results and outstanding native checks in the bug report before updating the ledger.

## Verification record

Verified on Windows on 2026-11-27 using SDK `11.0.100-rc.3.26522.148` targeting .NET 10. The solution built with six existing SA1118 warnings in `GamebookDatabaseValidatorTests.cs`. The bounded Debug run passed all 778 tests (481 desktop, 163 infrastructure, 74 domain and 60 application).

```powershell
dotnet build Gamebook.slnx --nologo --verbosity quiet
.\src\tests\Invoke-BoundedTests.ps1 -Target Gamebook.slnx -TimeoutSeconds 360
```

| Area | Acceptance check |
| --- | --- |
| Reader | Headless tests dismissed the startup picker by button, Escape and window close. Native automation cancelled the picker, reopened it from the empty reader and started reading. [Empty reader](../validation/2026-11-27-desktop-ux/reader-after-cancel.png) |
| Window sizing | Both native frames filled the 2560 × 1002 working area on maximize and returned to their original bounds on restore. Native checks used 100% display scaling. Sizing tests also covered 150% and 200%. [Before](../validation/2026-11-27-desktop-ux/before.json) · [After](../validation/2026-11-27-desktop-ux/after.json) |
| Entries | At 320 × 240, 640 × 480 and 960 × 640, headless checks verified command order, keyboard access to Save and Save and new entry, sidebar alignment and available editing space. Native automation opened modeless help and saved a passage with two choices. [Entry and choices](../validation/2026-11-27-desktop-ux/entries.png) · [Story text help](../validation/2026-11-27-desktop-ux/prose-help.png) |
| Characters | The native sidebars both measured 291 pixels. Tests also dragged each splitter, switched tabs with independent entry and character histories, and exercised pending colour edits, renamed characters and deleted visits. A saved speaking line appeared under its scene in References, and Open entry returned to that passage. [Properties](../validation/2026-11-27-desktop-ux/character-properties.png) · [References](../validation/2026-11-27-desktop-ux/character-references.png) |
