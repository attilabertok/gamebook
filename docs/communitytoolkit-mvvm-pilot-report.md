# CommunityToolkit.Mvvm Pilot: Decision and Planning Handoff

**Read this first:** two variants were evaluated. The original, approved one-class pilot is preserved as [exact tested source](superpowers/validation/2026-11-18-communitytoolkit-character-item/CharacterItemViewModel.tested-toolkit.cs.txt). During final validation another writer moved the dependency into `Gamebook.UI`, made `ViewModelBase<T>` inherit `ObservableObject`, and changed the item to use that shared base. Those edits were preserved and evaluated separately; the current checkout contains that broader version. The original measurements below and the shared-base section have distinct evidence. No concurrent application code was overwritten or represented as this pilot's authored changes.

## Recommendation

**Retain the pilot and prepare a staged adoption plan for notification infrastructure.** The toolkit removes repetitive event/setter plumbing while preserving the observed character-item behavior. The benefit is modest for one class: 13 physical lines, with custom colour behavior still explicit. The stronger reason to consider adoption is the repeated notification infrastructure across both applications.

The next agent should plan conservative `ObservableObject`/`SetProperty` adoption first. Source-generated properties, commands, validation and messaging need separate evidence gates. This trial does not establish their benefit or authorize migrating them automatically.

## Provenance and scope

- Approved plan: [character-item trial](superpowers/plans/2026-11-18-communitytoolkit-character-item-trial.md).
- Trial branch: `spike/communitytoolkit-character-item`, created from `feature/editor-ux` at `73529b7897b25970a7190b2b9f80d7db7e9a6334`.
- The comparison uses the **current dirty worktree captured before migration**, not that commit. Existing staged/unstaged/untracked work was carried forward. No commit, stash, reset or unrelated staging was performed. Checking out the branch in a clean clone will not reconstruct this uncommitted baseline.
- Production changes: central package pin, editor project reference/notice copying, and `CharacterItemViewModel`. No other view model, command, DI registration, view, reader or domain/persistence code changed for the pilot.
- Verification-tool adjustment: the native probe explicitly selects its unique starting-entry search result before starting, using its existing owned-window click helper. An initial smoke attempt stopped at reader startup while relying on retained preselection. This is a harness flow adjustment; it does not alter the picker or attribute that behavior to the editor-only toolkit.
- Package: `CommunityToolkit.Mvvm` **8.4.2**. The chosen `net8.0` asset has no additional runtime package dependencies for this application's `net10.0` target. The reader's runtime/assets do not contain the toolkit.

The original source/manifests and index snapshot were saved outside the repository at `%TEMP%/gamebook-mvvm-pilot-7812d3e6cd484858ac1613c5d0ae521a`. Repository handoff evidence includes the [original class](superpowers/validation/2026-11-18-communitytoolkit-character-item/CharacterItemViewModel.before.cs.txt), [comparison](superpowers/validation/2026-11-18-communitytoolkit-character-item/comparison.json), and [before](superpowers/validation/2026-11-18-communitytoolkit-character-item/characterization-before.json)/[after](superpowers/validation/2026-11-18-communitytoolkit-character-item/characterization-after.json) observations. These remain useful if temporary test results are cleaned up.

## Implementation and code impact

`CharacterItemViewModel` now inherits `ObservableObject`; its explicit event and private raiser were removed. Only the `EditName` setter uses `SetProperty(ref editName, value ?? string.Empty)`. Normalization still occurs before comparison. All nine explicit dependent-notification calls, the colour-editor subscription, constructor and existing properties/operations remain intact. No source-generator attributes are used.

| Measurement | Before | After |
| --- | ---: | ---: |
| Target class physical lines | 88 | 75 |
| Nonempty source lines | 67 | 56 |
| Target source bytes | 2,668 | 2,288 |
| Existing public member signatures retained | 31 | 31 |
| Added characterization/comparison test source | 0 | 150 lines |
| Editor assembly | 395,776 bytes | 395,264 bytes |
| Added toolkit runtime DLL | 0 | 146,760 bytes |
| Added bundled license/notice text | 0 | 9,758 bytes |

Physical source reduction is **14.8%**; nonempty reduction is **16.4%**. The source tree grows overall because it gains verification code: the two C# files together add a net 137 physical lines. The PE assembly difference is not a performance benchmark. The package download is 1,314,190 bytes and includes multiple framework assets/analyzer versions; that is different from its runtime footprint. Total published size and trimmed output were not measured.

The library makes ownership of standard notification plumbing clearer. It does **not** simplify the domain-specific dependency graph, pending-colour rules or subscription lifetime. A small shared handwritten helper could also remove repetition; the library's value is standardization and avoiding maintenance of that helper family across the UI layer. Do not extrapolate source savings to other classes without measuring them.

## Behavior comparison

Three characterization tests ran successfully **before** the migration and the same source/hash ran afterwards. Generated ordinary data and SUTs use existing Bogus/AutoFixture customizations. A complemented colour channel guarantees a genuinely different valid colour.

| Observed scenario | Ordered PropertyChanged events | State and event sequence |
| --- | ---: | --- |
| Null name normalized; equal empty value assigned | 1 | Equal |
| Valid colour edited | 15 | Equal |
| Colour reverted | 15 | Equal |
| Invalid hex entered | 4 | Equal |
| Invalid hex corrected | 17 | Equal |
| Current colour marked persisted | 4 | Equal |
| Equal colour marked persisted again | 4 | Equal |

All seven snapshots and all **60 ordered notifications** match. Repeated `MarkPersisted` still raises all four notifications even for an equal value. Invalid text still retains its editing/error state, disables Apply and permits recovery. Existing colour/save/selection tests also pass.

### Additive API behavior

This is not literally an unchanged CLR public surface: the base class changes from `object` to `ObservableObject`, adding `INotifyPropertyChanging`, its event and two public accessors. Reflection found no missing prior member signature. The probe observed one new `EditName` changing event while the old name was still present, followed by the existing changed event. Equal-value assignment emits neither.

The explicit colour-dependent raiser calls do not automatically acquire corresponding changing events. Existing `PropertyChanged` consumers preserve their observed behavior; new consumers must not assume a complete before/after dependency graph. The next agent must explicitly accept or revise this contract. No claim is made about binary serialization, external plugins or every possible input/observer.

## Validation and limitations

- Fresh unchanged desktop build: succeeded, zero incremental warnings/errors; existing focused tests: **26 passed**.
- Pre-migration characterization: **3 passed**. Test probe compilation/style issues were corrected without changing production code.
- Post-migration focused gate: **29 passed**; strict JSON comparison verifies the seven observations and unchanged test-source hash.
- Solution build and legacy-artifact verifier: succeeded; full suite **541 passed** (Domain 74, Application 60, Infrastructure 91, Desktop 316), peak private memory **123 MB per owned process**. Limits were 512 MB/process and 180 seconds/command.
- Restore-driven recompilation exposed existing diagnostics in untouched Domain/UI/Infrastructure/test files. Final solution build reported six existing Infrastructure-test SA1118 warnings; focused build reported two existing nullable test warnings. No pilot-file or toolkit warning was introduced. Incremental/cold build timings are not comparable benchmarks.
- The original one-class native attempt stopped at the reader startup selection step. The successful rerun used the concurrently rebuilt shared-base binaries; its result belongs to the separate variant below. The original 541-test and exact-trace results remain tied to the captured one-class implementation.
- Fresh independent review found no Critical/Important issue and independently verified hashes, metrics, retained signatures and exact observations. Its minor clarification about focused tests versus snapshot comparison is incorporated below. Staged-index content also matches the captured baseline hash.

The focused tests and exact-order comparison are separate checks: several colour cases assert selected notifications and emit the full trace for comparison. Reproducing the exact-order result requires extracting the `MVVM-PILOT:` JSON from the TRX test output and comparing each scenario's state and ordered `PropertyChanged` array with `characterization-before.json`; rerunning the 29 tests alone does not enforce every recorded event order. A broader migration plan should turn required ordering contracts into regression assertions.

The native `editor-selected-entry` capture occurs immediately after selection, before the probe waits for entry loading, so it can show the transient new-entry form. The subsequent draft/save assertions and preview/playtest captures establish the loaded-entry behavior; do not interpret that early image as a settled-state visual comparison.

Only SDK `11.0.100-rc.3.26522.148` is installed here; validation targets .NET 10 but uses that preview SDK. A .NET 10 SDK/CI build remains an adoption gate. Release/AOT/trimming, source-generated members, command concurrency/cancellation, runtime allocation/latency benchmarks and actual screen-reader speech were not evaluated by this pilot.

## Concurrent shared-base variant

The current variant was authored concurrently outside this pilot's scoped edits. Its source/manifests were snapshotted and hash-guarded before and after separate verification. See [shared comparison](superpowers/validation/2026-11-18-communitytoolkit-character-item/shared-base-comparison.json) and [characterization observations](superpowers/validation/2026-11-18-communitytoolkit-character-item/characterization-shared-base.json).

The toolkit package and notice copying live in `Gamebook.UI`; `ViewModelBase<T>` inherits `ObservableObject` and overrides `OnPropertyChanged(PropertyChangedEventArgs)` to log before forwarding. The item derives from `ViewModelBase<CharacterItemViewModel>` and calls `base(null)`, retaining its public constructor. Unlike the isolated pilot, the reader now receives the toolkit and inherited changing-event interface through the shared base.

| Measurement | Original captured baseline | Shared-base variant |
| --- | ---: | ---: |
| Character item physical lines | 88 | 76 |
| Shared base physical lines | 43 | 41 |
| Combined physical lines | 131 | 117 |
| Same state/ordered-notification observations | — | 7/7, all 60 events |
| Prior character-item public signatures missing | — | 0 |

Independent execution of the full solution/artifact check passed **544 tests** (74 Domain, 60 Application, 91 Infrastructure, 319 Desktop), with zero build warnings/errors and peak private memory **197 MB/process**. Three concurrent shared-base tests account for the count increase; they cover changing-interface exposure, item inheritance, and logging before notification. The unchanged three characterization cases also passed and emitted the same seven states and 60 ordered changed events.

The successful native run began at 02:53 UTC after the concurrent binaries were rebuilt at 02:49 UTC. It passed reader history/restart/book switching, editor draft/save protection, character navigation/colour apply, preview/playtest, saved-colour refresh and missing-target recovery at actual 96 DPI/system dark appearance. Peak private memory was **209 MB/process**. Only generated books and app copies were used; OS settings and clipboard were unchanged. See [native report/screenshots](superpowers/validation/2026-11-18-communitytoolkit-character-item/native/evidence.json). Binary hashes were not captured before copying, so the timing/source/runtime-package checks are the attribution evidence.

This shared-base arrangement aligns with the existing logging abstraction and avoids a separate inheritance convention for the item. It is a plausible foundation for the next plan, with a wider API/dependency scope than the approved one-class trial. The fresh independent code review covered the original pilot; it did not cover these concurrent production edits. A future adoption plan must begin by acknowledging whichever variant is retained and reviewing the shared-base change explicitly.

## Inputs for the next planning agent

Read the actual classes and [source inventory](superpowers/validation/2026-11-18-communitytoolkit-character-item/candidate-inventory.json). Its 14 matches are static search results, not 14 interchangeable migration targets; the migrated item is recorded separately.

| Candidate area | Planning concern |
| --- | --- |
| `ChoiceDraftViewModel` | Small next case: setter helpers plus explicit movement/error notifications. |
| `TargetPickerViewModel` | Search/selection clearing, null normalization and dependent availability. |
| `ValidationResultsViewModel` | Reference equality and explicit selected-result/dependent notifications. |
| `ColorEditorViewModel` | Invalid/intermediate text, channel bounds, RGB/picker/hex synchronization and separate `ColorChanged` event. |
| `CharactersViewModel` | Selected-child subscriptions, pending-colour decisions, async busy state and versioned reference loading. |
| Editor `MainWindowViewModel` / `EntryEditorViewModel` | Dirty/saved baselines, creation context, rename synchronization, save sequencing and validation. |
| `PlaytestViewModel` / `EditorNavigationService` | Derived state and history notifications around existing reducer/navigation effects. |
| Shared `ViewModelBase<T>` and reader subclasses | Resolve single inheritance centrally; preserve logging before notifications and constructor/DI contracts. Reader MainWindow, EntryPicker and ReaderActions use this base. |
| `BusyStateCapability` | Infrastructure with nesting/lifetime semantics; do not replace its operation authority with unrelated toolkit busy flags. |

A full adoption plan should:

1. Specify a shared notification/logging policy and the accepted `PropertyChanging` surface. Keep Toolkit out of Domain/Application/Infrastructure and preserve pure reducers, immutable projections and named effect boundaries.
2. Characterize each setter's normalization, equality, notification order and intentional equal-value refreshes before migration. Preserve accessible bindings, parent/child subscriptions and shutdown behavior.
3. Prove one source-generated property case separately, including normalization before comparison, accessor visibility, dependent notifications, StyleCop and generated-code diagnostics. Keep manual setters where they express required behavior more clearly.
4. Evaluate commands independently. The current `DelegateCommand` checks availability and suppresses cancellation; reader/editor guards and lifetimes own errors, operation tracking and session disposal. Preserve one command/busy authority, UI-thread behavior, cancellation, exception ordering and the book-replacement self-wait regression. Do not assume `AsyncRelayCommand` defaults are equivalent.
5. Define per-slice rollback, focused/full regression gates, .NET 10 SDK/Release packaging checks, and native save/rename/colour/navigation/session-switch journeys. Measure production source reduction and dependency/tooling cost per slice.

Do not migrate immutable presentation records or pure projection/parser/history functions merely because their names end in `ViewModel`. DI replacement, messenger adoption, validation-framework replacement and broad UI redesign remain separate decisions.

## Retention and rollback

The library remains on the pilot branch for review, with concurrent shared-base edits preserved. Existing index content and unrelated work are preserved; no merge/push/commit is included. The exact original one-class result is available in the evidence artifact. Its selective rollback consists of restoring the target class from its captured pre-trial source and removing that variant's package/reference/notice entries, after checking intervening edits. Those instructions are **not** permission to undo the concurrent shared-base changes: resolve their ownership/scope first. The tests also work with the original class and can remain. Do not reset the branch or restore manifests from `HEAD`, which would discard unrelated baseline work.

Sources for planning: [pinned NuGet package](https://www.nuget.org/packages/CommunityToolkit.Mvvm/8.4.2), [ObservableObject contract](https://learn.microsoft.com/en-us/dotnet/communitytoolkit/mvvm/observableobject), and [observable-property generator documentation](https://learn.microsoft.com/en-us/dotnet/communitytoolkit/mvvm/generators/observableproperty). Current package assets/source and measured observations take precedence over assumptions from later documentation.
