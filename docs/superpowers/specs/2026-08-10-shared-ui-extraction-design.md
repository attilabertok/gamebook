# Shared UI Extraction Design

## Goal

Extract duplicated Reader/Editor UI mechanics without coupling their
application-specific workflows.

## Project

Rename `Gamebook.Desktop.Shared` to `Gamebook.UI`, reflecting that both
applications use it. It remains a small Avalonia-neutral utility project.

## Shared Components

- Window operation lifetime tracking and the async service-provider host.
- Local SQLite (`*.db`) file-picker primitives for opening an existing file and
  choosing a new file destination.
- The existing modal dialog lifecycle helper.

## Boundaries

Reader and Editor retain their own composition roots, database validation,
switching workflows, dialogs, state, and user-facing messages. Reader uses the
shared existing-file picker; Editor uses both picker operations. The shared
project does not reference Application, Infrastructure, Reader, or Editor.

## Validation

Shared lifecycle and picker tests verify cancellation, shutdown/disposal,
local-path handling, file types, and unavailable picker support. Existing
Reader/Editor workflow tests verify each app remains correctly wired.
