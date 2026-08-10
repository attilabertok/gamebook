# Shared UI Extraction Design

## Goal

Extract duplicated Reader/Editor UI mechanics without coupling their
application-specific workflows.

## Project

Rename `Gamebook.Desktop.Shared` to `Gamebook.UI`, reflecting that both
applications use it. It is Avalonia-dependent but application-independent: it
references Avalonia storage APIs, never Application, Infrastructure, Reader, or
Editor.

## Shared Components

- Window operation lifetime tracking and the async service-provider host.
- Local SQLite (`*.db`) file-picker primitives for opening an existing file and
  choosing a new file destination. The shared picker returns structured
  selected/cancelled/unavailable/non-local outcomes; Reader and Editor map
  those outcomes to their own messages and workflows.
- The existing modal dialog lifecycle helper.

## Boundaries

Reader and Editor retain their own composition roots, database validation,
switching workflows, dialogs, state, and user-facing messages. Reader uses the
shared existing-file picker; Editor uses both picker operations. The shared
project does not reference Application, Infrastructure, Reader, or Editor.

The rename updates project directory/name, namespaces, `Gamebook.slnx`,
production and test `ProjectReference`s, and test assembly visibility. No
`Gamebook.Desktop.Shared` path or namespace remains after the change.

## Validation

Shared lifecycle tests verify cancellation, queued UI closure waiting,
post-shutdown rejection, idempotent disposal, and both synchronous and
asynchronous service-provider disposal. Picker tests verify `*.db` options,
cancelled/unavailable/non-local outcomes, and local paths. Existing
Reader/Editor workflow tests use concrete shared-picker adapters at least once
to verify wiring; fake pickers remain for app-specific workflow decisions.
