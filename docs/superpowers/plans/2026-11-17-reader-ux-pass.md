# Reader UX Pass Plan

> **For agentic workers:** Use superpowers:executing-plans for the assessment. Do not invoke an implementation workflow for reader product changes until the findings and fix plan are approved. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Review the reader with the same attention to interaction flow, state, accessibility, and architecture as the editor, then produce prioritized, evidence-backed fixes.

**Architecture:** Preserve ReaderReducer/ReaderController as the functional core. Separate assessment of app behavior from reusable presentation mechanics; coordinate shared extraction through the linked plan.

**Tech Stack:** .NET 10, Avalonia 12, EF Core/SQLite, xUnit v3, FluentAssertions, Bogus, AutoFixture, native Windows UI Automation.

**Spec:** `docs/superpowers/specs/2026-11-17-reader-ux-and-shared-ui-design.md`.

**Status:** Supporting assessment reference. Baseline findings and approved fixes have been carried into [the integrated ten-task plan](2026-11-17-reader-ux-implementation.md) and implemented. See [reader review](../../reader-ux-review.md) for observed findings and [reader validation](../../reader-ux-validation.md) for automated/native evidence and pending human checks. These eight assessment groups are not additional implementation tasks; their original checklists remain below for acceptance reference.

## Global Constraints

All constraints in the spec apply. In particular: preserve schema and existing story/history semantics; no unapproved bookmarks, durable progress, default-start changes, or reader detail links. Use the current UI library rather than a second project unless the proposal changes. Preserve functional style, named predicates/enums, centralized dialogs, autosizing, generated ordinary test data, and the dirty checkout. Runtime checks must monitor owned processes with 512 MB/180-second budgets and use isolated books.

## Review Focus

1. A long new passage must not become effectively unread because automatic scrolling lands at its end.
2. Twenty long choices must not consume the entire story viewport or hide navigation/recovery controls.
3. Failed or cancelled navigation/book replacement must retain the current reading path and usable session.
4. Reader start selection currently persists configuration; record cross-app effects rather than silently treating it as session-only.
5. Keyboard events, focus, supplementary mentions, and modal close/cancellation must not become unintended story choices or restart actions.

## Task 1: Establish the reader baseline and evidence fixtures

**Inspect:** `src/Gamebook.Desktop/App.axaml.cs`, `DesktopComposition.cs`, `MainWindow.axaml(.cs)`, `ViewModels/MainWindowViewModel.cs`, `src/Gamebook.Domain/ReaderReducer.cs`, `src/Gamebook.Application/ReaderController.cs`, existing reader/lifetime tests.

**Create:** `docs/reader-ux-review.md`, `docs/reader-ux-validation.md`; isolated fixtures and scripts under this plan's own ignored execution workspace. If a reusable bounded runner is needed, coordinate its versioned location with shared-UI Task 1 rather than depending on the editor plan's scratch directory.

- [ ] Map first launch and Open book separately, recording exact storage writes, prompts, initial selection, cancellation, and close behavior.
- [ ] Build a fixture matrix: configured/unconfigured/missing start, empty book/entry, branching/cyclic story, missing target, Unicode speakers/mentions, long passages, long identities, twenty choices, and a long reading history.
- [ ] Use generated ordinary data, record fixture seeds/intentional boundaries, and keep every book within an isolated workspace.
- [ ] Establish build/test baseline using the bounded runner; record the current suite count rather than assuming the editor's latest count remains current.
- [ ] Record application version/source baseline, viewport, DPI, theme, input method, and process-memory observations for each native run.

**Acceptance:** Another person can reproduce each fixture and distinguish source observations, automated evidence, and human usability observations.

## Task 2: Review book identity, startup, and restart intent

**Inspect:** `MainWindow.axaml(.cs)`, `Views/EntryPickerDialog.axaml(.cs)`, `ViewModels/EntryPickerViewModel.cs`, `ViewModels/MainWindowViewModel.cs`, `ReaderDatabaseSelectionWorkflow.cs`.

- [ ] Exercise normal startup with a remembered start and with no valid start. Test empty list and Cancel without assuming that closing the app is the desired UX.
- [ ] Observe whether readers can identify the active book and understand the entry picker without knowing Act/Chapter/Scene codes.
- [ ] Demonstrate Home → confirmation → restart and Cancel. Record whether the label predicts the actual loss of the reading path.
- [ ] Record `InitializeAsync`/`SaveStartEntry` effects and compare first launch with Open book's configured-start path. Capture this as an explicit product decision, not an incidental UI cleanup.
- [ ] Evaluate friendly book identity and optional technical details as proposals; avoid forcing author identifiers or spoilers into the reading surface.

**Acceptance:** Findings specify the trigger, actual behavior, user consequence, source evidence, and proposed recovery/wording. Startup persistence decisions are visibly unresolved until approved.

## Task 3: Review reading, choices, and history as one journey

**Inspect:** `MainWindow.axaml(.cs)`, `ViewModels/MainWindowViewModel.cs`, `src/Gamebook.Domain/ReadingFrame.cs`, `ReaderState.cs`, `ReaderReducer.cs`.

- [ ] Read a long entry, choose a destination, and record which part of the new passage is initially visible. Compare the current `TranscriptEndAnchor.BringIntoView` behavior with the reader's ability to start the passage.
- [ ] Traverse A → B → C, go Back/Forward, then choose a different branch. Include repeated entries and a cycle; verify transcript, choices, and history stay consistent.
- [ ] Exercise terminal entries and empty placeholders. Distinguish an intentional ending from absent content where the available data permits it.
- [ ] Attempt double activation and navigation while loading; verify one coherent transition and useful feedback.
- [ ] Record focus and scroll position before/after each action. Propose a policy only after observing the journey; do not copy editor tree/focus behavior into the reader.

**Acceptance:** Include annotated screenshots or event traces and acceptance scenarios for every confirmed reading-flow issue. Preserve reducer semantics in proposed fixes.

## Task 4: Review responsive layout and reading comfort

**Inspect:** `MainWindow.axaml`, `StoryTextBlock.cs`, `App.axaml`, picker/error/restart views; coordinate generic constraints with Gamebook.UI.

- [ ] Test small and large available working areas, including 960×640 as a stress viewport; test long prose, identifiers, choices, and twenty-choice entries.
- [ ] Check whether the fixed horizontal toolbar or pinned choice row clips content or squeezes the transcript. Verify controls by bounding rectangles as well as UIA IsOffscreen, which alone is insufficient for clipped elements.
- [ ] Inspect both themes for reading width, font size, line/paragraph spacing, wrapping, speaker contrast, selected-choice distinction, and visible focus.
- [ ] Evaluate text selection/copy and reading-preference expectations without promising a new preferences feature.
- [ ] Record native 100%, 150%, and 200% results separately. Do not change the user's system settings to fabricate evidence; use an available configured display or a human-assisted run.

**Acceptance:** Proposals favor content sizing, scrolling, and proportional constraints. Any suggested numeric reading-width/font defaults are justified by observations and remain reviewable.

## Task 5: Review keyboard and accessibility behavior

**Inspect:** `MainWindow.axaml(.cs)`, picker/dialog views, `StoryTextBlock.cs`, `Gamebook.UI/CharacterTextRenderer.cs`.

- [ ] Complete startup → choose → Back/Forward → ending → restart/cancel → Open/cancel with keyboard only.
- [ ] Inventory accessible names, roles, enabled/loading states, focus order, focus restoration, and full readable labels for long choices and selector items.
- [ ] Use actual input-pipeline tests and native key input for shortcuts; event-handler invocation alone does not establish routing behavior. Cover modified keys and normal text selection/copy.
- [ ] Check the transcript and choice lists with a screen reader: reading order, new-content announcement, duplicated announcements, and the distinction between prose and actionable choices.
- [ ] Verify plain, unknown, escaped, multiword, and Unicode mentions remain readable. Supplementary information must not follow a story entry or change history.
- [ ] Verify the explicit colour requirement: speaker labels and mentions use the saved editor-selected colour for each referenced character, case-insensitively. Include multiple differently coloured mentions inside another speaker's dialogue, missing character data, Back/Forward, restart/reopen after a colour edit, and two books with the same name but different palettes. Record the current missing mention-colour behavior as a required parity gap; coordinate implementation with shared-UI Task 3.

**Acceptance:** Separate UIA metadata checks from observed screen-reader speech. Record untested input/assistive-technology cases explicitly.

## Task 6: Review failure, loading, switching, and shutdown recovery

**Inspect:** `ReaderDatabaseSelectionWorkflow.cs`, `ErrorDialogService.cs`, `UiOperationGuard.cs`, `DialogWindowHost.cs`, `MainWindow.axaml.cs`, App/session-root coordination.

- [ ] Fail an entry load and a choice-target load. Verify current transcript/history remain usable and messages offer an understandable next step.
- [ ] Cancel file selection; reject an invalid/unconfigured book; fail candidate startup; close during a load; cancel/close a modal repeatedly.
- [ ] Verify the active book and reading path survive failed replacement and that only obsolete operations/session roots are cancelled/disposed.
- [ ] Assess busy-state visibility, disabled commands, double activation, retry routes, and whether errors expose unnecessary SQL/implementation detail.
- [ ] Cross-reference existing cancellation/lifetime tests; add a failing regression only when the assessment establishes a defect and its fix is approved.

**Acceptance:** Each failure has an observed recovery route and a retained-state assertion, not just an error screenshot.

## Task 7: Map common UI and reader-specific responsibilities

**Inspect:** both applications plus `src/Gamebook.UI`; use the shared-UI plan's inventory.

- [ ] Classify concrete duplicates as shared mechanisms, app policies, or superficially similar screens with different purposes.
- [ ] Identify which confirmed reader fixes depend on shared dialog hosting, sizing, line rendering, or operation handling.
- [ ] Review the proposed extraction interfaces against actual cancellation, ownerless startup, styling, and callback needs. Do not move app view models or EF into Gamebook.UI.
- [ ] Keep character-detail navigation as an optional design track until the user chooses its reader surface. Include history invariants if proposed.

**Acceptance:** A dependency map supports both plans and prevents the UI library becoming a container for reader/editor business rules.

## Task 8: Prioritize findings and refine the integrated plan

**Create:** the completed review and validation record. Update findings and rulings in [the integrated implementation plan](2026-11-17-reader-ux-implementation.md); do not create a competing implementation roadmap.

- [ ] Rank confirmed findings by user impact: blockers/data or reading-path loss, interaction failures, reading/accessibility friction, then polish. Distinguish hypotheses and optional features.
- [ ] For every finding record: ID, priority, scenario, actual/expected behavior, evidence, affected files/layer, proposed change, acceptance test, dependencies, and open product decisions.
- [ ] Produce separate quick fixes and larger design decisions. Link shared-UI dependencies and explicit non-goals; preserve intentional existing reader semantics until changed deliberately.
- [ ] Present the review and concrete fix plan for approval. Do not quietly turn assessment into implementation or mark missing human evidence complete.

**Acceptance:** Every recommended change is actionable and traceable to evidence. Approval can cover individual fixes or shared extraction without accepting unrelated features.

## Execution and handoff

This document is an assessment checklist supporting Tasks 1 and 10 of the integrated ten-task implementation plan, not eight additional implementation tasks. Record the baseline before refactoring and carry findings into that roadmap. Rerun affected journeys after extraction. Any behavior beyond its approved scope requires a concrete plan adjustment. Do not commit unrelated staged/unstaged work or overwrite AGENTS.md.
