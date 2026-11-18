# Reader UX Review

## Baseline and scope

Implementation baseline: 2026-11-17, existing `feature/editor-ux` checkout. Preserve its staged, unstaged, and untracked changes. The integrated ten-task plan is the execution authority. This record distinguishes source inspection from observed interaction evidence.

## Findings register

| ID | Priority | Baseline evidence | Implemented behavior and verification |
| --- | --- | --- | --- |
| R01 | High | Source and renderer characterization: mentions lacked a palette; speakers already resolved colours. | Shared renderer uses each character's saved colour. Automated Unicode/escaping/fallback/two-book cases and native reader/preview/playtest RGB checks pass. Tasks 3/10. |
| R02 | High | Templated baseline: at 960×640 the twentieth choice was below the client area without a scroll ancestor. | Narrative and wrapping choices share one scroll surface. Headless light/dark layouts reach all twenty at 320×240; native scrolling passes at 960×640 and 640×480. Tasks 6/10. |
| R03 | Medium | Interaction tests reproduced the first paragraph above the viewport and failed-load/rerender offset jumps. | New passages reveal their beginning; complete-frame history restores offsets. Cycle/convergence/pruning/manual-input tests and native navigation pass. Task 7. |
| R04 | Medium | Source: static title; Home triggered restart. | Title/footer identify the book; Restart story describes its effect. Input-pipeline shortcuts, cancellation, prepared startup and native book replacement pass. Task 5. |
| R05 | Medium | Source: fixed, nonresizable picker with an unfiltered ComboBox. | Searchable wrapping list discloses configured-start writes. Small layouts, hidden selection, Enter/Escape, rollback and no-write cancellation pass; native search/start passes. Task 8. |
| R06 | Medium | Source: duplicate dialog and guarded-operation mechanisms. | Both apps use shared construction, hosting and operation mechanics. Automated cancellation/order/startup tests and repeated native reader/editor dialogs pass. Tasks 2/4. |

Loading and recovery feedback now derives from the same reader action authority as command availability. Tests cover delayed/failing operations and shutdown; only an unchanged, started reading frame permits the retained-path message. Detailed execution evidence and remaining acceptance checks are in [reader validation](reader-ux-validation.md).

## Existing semantics to preserve

Initial selection writes the configured starting entry; failed initialization restores its previous value. Prepared replacement windows initialize before activation and skip a second startup picker. Restart reloads saved character colours. Palette-loading failure falls back to readable uncoloured content. Candidate-book errors must propagate to the session-switch coordinator. Reader routing and Back/Forward remain reducer/controller decisions.

## Deferred decisions

Character-detail links, bookmarks, durable progress, live cross-process palette synchronization, and session-only start selection are outside this implementation. Screen-reader, native DPI, IME/clipboard, and representative-reader checks remain explicit acceptance work.
