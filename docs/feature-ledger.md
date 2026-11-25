# Feature ledger

Last reviewed: 2026-11-25. This is a manually maintained overview, not an
automatic reflection of implementation or feature-flag state.

| Feature | Status | Plan or specification | Notes |
| --- | --- | --- | --- |
| Automatic book schema upgrades | Complete | [Implementation and verification](superpowers/plans/2026-11-18-automatic-book-schema-upgrades.md#verification-record) | Both apps back up and upgrade recognized older books. All 690 solution tests and 20 native Windows checks passed. The verification record identifies the SDK used. |
| Book metadata and preview | Planned | [Implementation plan](superpowers/plans/2026-11-18-gamebook-metadata-and-preview.md) | Register `BOOK_METADATA` with the first metadata UI. Gate editing and preview after file selection. Keep validation, backup and schema upgrades active in both states. [Flag guidance](../README.md#feature-flags) |
| Feature flags | Complete | [Implementation and verification](superpowers/plans/2026-11-19-feature-flags.md#verification-record) | Both apps use Microsoft.FeatureManagement 4.8.0 and retain startup settings when switching books. The registry is empty. All 728 Debug tests and 87 focused Release tests passed. |
| Recently opened books | Planned | [Implementation plan](superpowers/plans/2026-11-19-recently-opened-books.md) | Independent five-book histories and suggested Open folders for reader and editor. |
| Typed game state variables | Status unverified | [Specification](gamebook-state-variables-copilot-spec.md) | Confirm implementation status before scheduling. |
| Conditional routing and content | Status unverified | [Specification](gamebook-conditional-routing-copilot-spec.md) | Depends on typed game state; confirm implementation status before scheduling. |
| JSON persistence provider | Deferred | [Backlog](backlog.md#persistence) | Tracked in the existing review follow-up backlog. |

## Statuses

- **Planned:** a plan exists; implementation has not been confirmed.
- **In progress:** implementation is underway.
- **Blocked:** work cannot continue until the noted blocker is resolved.
- **Complete:** implementation and its acceptance checks have been verified.
- **Deferred:** intentionally postponed.
- **Status unverified:** a document exists, but its implementation state has not
  been established.

Update the status and review date when work starts, blocks or completes; link
to the relevant plan, issue or evidence. Keep detailed checklists in the plan
or issue rather than duplicating them here. The ledger covers current planned
features, not every historical plan.
