# Button Placement Implementation Plan

> **For agentic workers:** Use superpowers:executing-plans for inline implementation and a fresh review at the end.

**Goal:** Implement B01–B06 from [the approved review](../../button-placement-ux-review.md).
**Architecture:** Application services choose confirmation defaults through a named enum. Shared dialog layout handles scrolling and action order. View composition groups existing commands without changing use cases.
**Tech stack:** C#, .NET 10, Avalonia, xUnit v3 / Avalonia.Headless, AutoFixture / Bogus.
**Spec:** `docs/button-placement-ux-review.md` (user explicitly requested implementation).

## Constraints

Preserve the dirty checkout and staging index; use `feat/button-placement` in this checkout, as previously requested. Leave changes uncommitted. Retain functional state transitions, central dialog factories, accessible names, shortcuts and automatic sizing. Test processes remain bounded to 512 MB and 180 seconds.

## Tasks

Each task follows failing regression → implementation → passing focused tests.

- [x] B01: Add `ConfirmationDefaultAction` to shared confirmation requests and editor factory APIs; explicitly cancel deletion/restart. Default discard-only prompts to Cancel. Order confirmation, draft, scope and start-picker actions with Cancel last. Test Enter, Escape, close-X and deliberate confirmation.
- [x] B02: Group editor navigation, creation, saving and inspection; move Delete entry into `Entry actions`. Verify wrapping, reachable commands, Tab order and existing authoring workflows.
- [x] B03: Keep Playtest history/restart above content; move Edit this entry and Close to a wrapping footer with Close last. Verify return intent and Escape.
- [x] B04: Put Create and use placeholder with its fields; keep Select target / Cancel in the footer. Require explicit activation, so Enter in placeholder fields cannot choose an existing target. Verify creation, selection, cancellation and narrow layouts.
- [x] B05: Group reader history and Open book, with Restart story separated. Preserve commands and cancellation.
- [x] B06: Separate character-level deletion from local Apply/Revert colour controls. Preserve confirmation and pending-colour behavior.

## Review and verification

Check 320×240, 640×480 and 960×640 layouts, long content, reverse tab navigation, disabled commands, and destructive defaults with real key events. Run the solution build and bounded suite; capture affected views where feasible. Request a fresh review of this change, address material findings and update the review with implementation evidence.
