# Feature ledger

Last reviewed: 2026-12-05. This is a manually maintained overview, not an
automatic reflection of implementation or feature-flag state.

| Feature | Status | Plan or specification | Notes |
| --- | --- | --- | --- |
| Fallout build and release automation | Planned | [Design](superpowers/specs/2026-12-05-fallout-build-release-pipeline-design.md) · [Implementation plan](superpowers/plans/2026-12-05-fallout-build-release-pipeline.md) | Fallout-owned build/test/package targets with generated GitHub Actions validation and tagged draft-release workflows; GitVersion remains the version authority. |
| GitVersion build versioning | Complete | [Release design](superpowers/specs/2026-12-04-gitversion-design.md) · [Implementation plan](superpowers/plans/2026-12-04-gitversion.md#chunk-2-embed-and-inspect-app-versions) | Commit messages determine the reader/editor release candidates; both app assemblies were verified with matching SemVer and source commit metadata. The maintainer chooses when to tag 1.0. |
| Versioned release artifacts and release notes | Complete | [Release design](superpowers/specs/2026-12-04-gitversion-design.md) · [Implementation plan](superpowers/plans/2026-12-04-gitversion.md#final-acceptance-and-feature-ledger-updates) · [Fallout pipeline](superpowers/specs/2026-12-05-fallout-build-release-pipeline-design.md) | Clean alpha/stable archives, promotion rollback and immutable-source protections passed; git-cliff's explicit prerelease/stable range checks passed independently. |
| Automatic book schema upgrades | Complete | [Implementation and verification](superpowers/plans/2026-11-18-automatic-book-schema-upgrades.md#verification-record) | Both apps back up and upgrade recognized older books. All 690 solution tests and 20 native Windows checks passed. The verification record identifies the SDK used. |
| Book metadata and preview | Planned | [Implementation plan](superpowers/plans/2026-11-18-gamebook-metadata-and-preview.md) | Register `BOOK_METADATA` with the first metadata UI. Gate editing and preview after file selection. Keep validation, backup and schema upgrades active in both states. [Flag guidance](../README.md#feature-flags) |
| Feature flags | Complete | [Implementation and verification](superpowers/plans/2026-11-19-feature-flags.md#verification-record) | Both apps use Microsoft.FeatureManagement 4.8.0 and retain startup settings when switching books. Temporary rollout registrations include `CHOICE_LAYOUT` (GBT-008) and `CHARACTER_MENTION_ALIASES` (GBT-004). All 728 Debug tests and 87 focused Release tests passed. |
| Recently opened books | Complete | [Implementation and verification](superpowers/plans/2026-11-19-recently-opened-books.md#verification-record) | Each app keeps its last five books and suggests its last folder. All 762 solution tests passed. Native Windows checks verified restart, missing files, draft cancellation and editor book creation. |
| Typed game state variables | Status unverified | [Specification](gamebook-state-variables-copilot-spec.md) | Confirm implementation status before scheduling. |
| Conditional routing and content | Status unverified | [Specification](gamebook-conditional-routing-copilot-spec.md) | Depends on typed game state; confirm implementation status before scheduling. |
| JSON persistence provider | Deferred | [Backlog](backlog.md#persistence) | Tracked in the existing review follow-up backlog. |

## Bugs and tasks

| Item | Status | Record or evidence | Notes |
| --- | --- | --- | --- |
| GBB-001: Character mention alignment | Complete | [Bug and resolution](bugs/GBB-001.md#resolution) | Editor preview and playtest layout and navigation regressions are documented. |
| GBB-002: Character mentions in choices | Complete | [Bug and resolution](bugs/GBB-002.md#resolution) | Reader, preview and playtest choice rendering regressions are documented. |
| GBB-003: UI order and window issues | Complete | [Resolution](bugs/GBB-003.md#resolution) · [Verification and screenshots](superpowers/plans/2026-11-26-desktop-ux-corrections.md#verification-record) | All four work items verified. Native Windows checks covered reader retry, maximize and restore, sidebar widths and opening an indexed character scene. All 778 solution tests passed. |
| GBT-001: Parameter review | Complete | [Task](tasks/GBT-001.md) · [Audit plan](superpowers/plans/2026-11-26-parameter-review.md) · [Review and cleanup order](reviews/2026-11-26-parameter-review.md) | Classified 605 declaration sites across 532 source files. The implementation is tracked separately below. |
| GBT-001 implementation: Parameter cleanup | Complete | [Implementation, compatibility, and verification](reviews/2026-11-26-parameter-review.md#implementation-and-compatibility) | Migrated editor and reader workflows, storage ports, shared UI, and test doubles. All 793 solution tests passed. |
| GBT-002: Logging review | Complete | [Task](tasks/GBT-002.md) · [Implementation and verification](semantic-logging-review.md#gbt-002-implementation) | Both apps own a process logger, correlate UI work and log storage failures at the translation boundary. All 802 tests passed. Native reader and editor startup and shutdown verified. |
| GBT-003: Test conventions | Complete | [Task](tasks/GBT-003.md) · [Implementation plan](superpowers/plans/2026-11-26-test-conventions.md) · [Project split](reviews/2026-11-26-test-conventions-review.md#physical-project-split) · [Unit naming audit](reviews/2026-11-26-test-conventions-review.md#unit-test-method-names) · [Domain and Infrastructure levels](reviews/2026-11-26-test-conventions-review.md#domain-and-infrastructure-levels) · [Unit fixture inheritance](reviews/2026-11-26-test-conventions-review.md#unit-fixture-inheritance) | All 134 unit methods follow the naming convention and live on derived member classes under public partial fixtures. All 172 unit cases passed. Remaining naming work is tracked for component and acceptance suites. |
| GBT-004: Character mention aliases | In progress | [Task](tasks/GBT-004.md) · [Approved design](superpowers/specs/2026-11-26-character-mention-aliases-design.md) · [Implementation and follow-up verification](superpowers/plans/2026-11-26-character-mention-aliases.md#3-render-aliases-and-preserve-the-intended-action) · [Temporary-flag verification](superpowers/plans/2026-11-26-character-mention-aliases.md#task-4-temporary-flag-verification) | Tasks 1–3 and task 4 host integration verified; the temporary `GAMEBOOK_FEATURE_CHARACTER_MENTION_ALIASES` opt-in defaults off. Both apps await startup evaluation, cache the resulting syntax for book switches, and start composition after the progress window is shown, keeping blocking provider and database work off the UI thread, and explicitly show a ready or failure window. Delayed startup success, failure, shutdown, promotion failure and a user closing the startup window during blocked database initialization are covered, the latter in a separate real-lifetime headless process that proves the process stays alive until initialization finishes and until host disposal completes, and covers failed initialization and closing a displayed failure window; a native launch was not run. Unset/false preserves legacy display, reference excerpt, validation and rename behavior; true enables alias rendering, target color/navigation, excerpt and saved rename. Component flag tests isolate alias and choice-layout settings even when both external variables are true. All 972 solution tests and the warning-as-error build pass. Flag retirement and permanent-syntax verification remain open. |
| GBT-005: OpenTelemetry | Planned | [Task](tasks/GBT-005.md) · [Design](superpowers/specs/2026-11-26-opentelemetry-design.md) | Design approved; implementation plan follows spec and user review. |
| GBT-006: Aspire host | Open | [Task](tasks/GBT-006.md) | Wrap the reader and editor in an Aspire host; coordinate with OpenTelemetry work. |
| GBT-007: Humanizer for user-facing counts | Complete | [Task](tasks/GBT-007.md) · [Design](superpowers/specs/2026-12-04-humanizer-user-facing-text-design.md) · [Implementation and verification](superpowers/plans/2026-12-04-humanizer-user-facing-text.md#verification-record) | Corrected editor count grammar and verified exact search excerpts. All 836 solution tests passed with .NET SDK 10.0.404. |
| GBT-008: Keep Add choice visible | In progress | [Task](tasks/GBT-008.md) · [Design](superpowers/specs/2026-12-04-add-choice-visibility-design.md) · [Implementation plan](superpowers/plans/2026-12-04-add-choice-visibility.md) | Responsive stacked layout and automated checks pass; native Windows acceptance remains before retiring the temporary flag. |
| GBT-009: Editor save orchestration | Planned | [Task](tasks/GBT-009.md) · [Design](superpowers/specs/2026-12-04-editor-save-orchestration-design.md) · [Plan](superpowers/plans/2026-12-04-editor-save-orchestration.md) | Separate save-operation policy from window-specific focus behavior. |
| GBT-010: Entry preview projection | Planned | [Task](tasks/GBT-010.md) · [Design](superpowers/specs/2026-12-04-entry-preview-projection-design.md) · [Plan](superpowers/plans/2026-12-04-entry-preview-projection.md) | Isolate preview transformation from draft coordination. |
| GBT-011: Character rename rewriting | Complete | [Task](tasks/GBT-011.md) · [Design](superpowers/specs/2026-12-04-character-rename-rewrite-design.md) · [Verification](superpowers/plans/2026-12-04-character-rename-rewrite.md#verification-record) | Isolated rewrite and length checks; rollback and cancellation verified with SQLite. |
| GBT-012: Character reference loading | Complete | [Task](tasks/GBT-012.md) · [Design](superpowers/specs/2026-12-04-character-reference-loading-design.md) · [Verification](superpowers/plans/2026-12-04-character-reference-loading.md#verification-record) | Extracted reference-load coordination while preserving bindings and operation behavior; all 863 solution tests passed. |
| GBT-013: Book validation checks | Complete | [Task](tasks/GBT-013.md) · [Design](superpowers/specs/2026-12-04-book-validation-checks-design.md) · [Verification](superpowers/plans/2026-12-04-book-validation-checks.md#verification-record) | Separate local and graph checks while preserving issue ordering; exact mixed-issue ordering and all acceptance checks passed. |

**Recommended order:** GBT-013, GBT-011, GBT-012, GBT-004, GBT-010,
then GBT-009. This stabilizes validation, rename transactions and reference
loading before aliases, while leaving independent preview and save refactoring
until afterward. The refactorings are not prerequisites; if aliases are urgent,
GBT-004 can go first and the refactoring tests can be adapted afterward.

## Statuses

- **Planned:** a plan exists; implementation has not been confirmed.
- **In progress:** implementation is underway.
- **Blocked:** work cannot continue until the noted blocker is resolved.
- **Complete:** implementation and its acceptance checks have been verified.
- **Deferred:** intentionally postponed.
- **Open:** a reported bug or requested task has not been verified complete;
  it may still need triage or a plan.
- **Status unverified:** a document exists, but its implementation state has not
  been established.

Update the status and review date when work starts, blocks or completes; link
to the relevant plan, issue or evidence. Keep detailed checklists in the plan
or issue rather than duplicating them here. The ledger covers current planned
features and the records in `docs/bugs/` and `docs/tasks/`, not every historical
plan.
