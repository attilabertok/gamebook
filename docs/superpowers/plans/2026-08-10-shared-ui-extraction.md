# Shared UI Extraction Implementation Plan

> **For agentic workers:** REQUIRED: Use superpowers:subagent-driven-development (if subagents available) or superpowers:executing-plans to implement this plan. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Rename the shared UI project and extract duplicated lifecycle hosting and SQLite picker mechanics.

**Architecture:** `Gamebook.UI` is Avalonia-dependent but application-independent. It supplies modal lifecycle support, operation lifetime hosting, and structured database picker outcomes; Reader and Editor retain their own workflows and messages.

**Tech Stack:** .NET 10, Avalonia, xUnit v3.

---

## Chunk 1: Shared Project and Lifecycle Hosting

### Task 1: Rename and consolidate lifecycle hosting

**Files:**
- Move: `src/Gamebook.Desktop.Shared/` → `src/Gamebook.UI/`
- Modify: `Gamebook.slnx`
- Modify: all `*.csproj` and source namespaces referencing `Gamebook.Desktop.Shared`
- Move/modify: Reader and Editor window-operation lifetime/service-provider host types
- Modify: `src/tests/Gamebook.Desktop.Tests/Gamebook.Desktop.Tests.csproj`
- Modify: lifecycle test files

- [ ] **Step 1: Write failing shared lifecycle tests**

Test shared operation tracking: cancellation on shutdown, shutdown waiting for
tracked work, post-shutdown rejection, idempotent host disposal, and both
synchronous and asynchronous provider disposal.

- [ ] **Step 2: Run focused tests**

Run:
`dotnet test Gamebook.slnx --filter FullyQualifiedName~WindowOperationLifetimeTests`

Expected: failure because the common host/lifetime types do not exist.

- [ ] **Step 3: Rename the project and extract common types**

Rename project/path/namespace to `Gamebook.UI`; update solution and all
references. Move the equivalent Reader/Editor operation-lifetime tracker and
async provider host into `Gamebook.UI` with app-neutral names. Preserve public
interfaces needed by each app or replace them with the shared contract.

- [ ] **Step 4: Update Reader and Editor wiring**

Register/use the shared operation lifetime and host in both composition/app
paths. Delete duplicate implementations only after the shared tests pass.

- [ ] **Step 5: Verify and commit**

```powershell
dotnet test Gamebook.slnx --filter FullyQualifiedName~WindowOperationLifetimeTests
dotnet test Gamebook.slnx --no-build
git add Gamebook.slnx src\Gamebook.UI src\Gamebook.Desktop src\Gamebook.Editor src\tests
git commit -m "refactor: share UI operation lifetime"
```

## Chunk 2: Shared Database Picker

### Task 2: Extract structured SQLite file-picker primitives

**Files:**
- Create: `src/Gamebook.UI/GamebookDatabaseFilePicker.cs`
- Modify: `src/Gamebook.Desktop/ReaderDatabaseSelectionWorkflow.cs`
- Modify: `src/Gamebook.Editor/EditorDatabaseSelectionWorkflow.cs`
- Modify: picker/workflow tests under `src/tests/Gamebook.Desktop.Tests`

- [ ] **Step 1: Write failing picker tests**

Cover common `*.db` file type options; selected local path; cancelled selection;
unavailable open/save capability; and non-local selection. Assert structured
outcomes, not Reader/Editor message text.

- [ ] **Step 2: Run focused tests**

Run:
`dotnet test Gamebook.slnx --filter FullyQualifiedName~DatabaseSelectionWorkflowTests`

Expected: failure because shared picker outcomes/primitives do not exist.

- [ ] **Step 3: Implement the shared picker**

Wrap `IStorageProvider` in `Gamebook.UI`. Return structured open/new outcomes
for selected, cancelled, unavailable, and non-local selections. Keep titles,
validation, database creation, and user-facing messages in Reader/Editor
workflows.

- [ ] **Step 4: Adopt in Reader and Editor**

Replace `AvaloniaReaderDatabaseFilePicker` and
`AvaloniaEditorDatabaseFilePicker` with adapters or direct use of the shared
picker. Preserve Reader open-only and Editor open/new workflows and their
existing validation behavior.

- [ ] **Step 5: Verify concrete wiring and commit**

```powershell
dotnet test Gamebook.slnx --filter "FullyQualifiedName~DatabaseSelectionWorkflowTests|FullyQualifiedName~ReaderDatabaseSelectionWorkflowTests|FullyQualifiedName~EditorDatabaseSelectionWorkflowTests"
dotnet test Gamebook.slnx --no-build
git add src\Gamebook.UI src\Gamebook.Desktop src\Gamebook.Editor src\tests
git commit -m "refactor: share gamebook database picker"
```

## Chunk 3: Delivery

### Task 3: Verify rename completeness

**Files:**
- Modify: `README.md` only if project structure is documented

- [ ] **Step 1: Check old references are absent**

```powershell
rg "Gamebook\.Desktop\.Shared|Gamebook\.Desktop\.Shared" src Gamebook.slnx
```

Expected: no matches.

- [ ] **Step 2: Run full validation**

```powershell
dotnet restore Gamebook.slnx
dotnet build Gamebook.slnx --no-restore
dotnet test Gamebook.slnx --no-build
```

- [ ] **Step 3: Commit documentation only if changed**

```powershell
git add README.md
git commit -m "docs: update shared UI project name"
```
