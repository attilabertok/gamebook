# Shared UI Architecture

Reader and editor reuse `Gamebook.UI`. Its dependencies remain Domain and Common; application workflows and database access stay in the executable/application/infrastructure layers.

| Component | Shared responsibility | Application responsibility |
| --- | --- | --- |
| `BookSelection` | Native database picker, selection results and recent-books menu | Supply recent paths and handle opening or creating a book |
| `Dialogs/WindowFactory` | Content and available-screen sizing | Choose a dialog and configure its request |
| `Dialogs/DialogHost` | Modal/modeless display, UI-thread cancellation, waiting for closure | Choose the owner and interpret the result |
| `MessageDialog`, `ConfirmationDialog` | Wrapping content, scrollable messages, standard keys | Titles, messages, action wording and business decisions |
| `Story` | Paragraphs, choices and character mentions rendered with the book's character palette | Project application line models and supply a book palette |
| `Operations` | Busy-state tracking, completion, cancellation, failure handling and callback ordering | Error presentation and recovery/close policy |
| `Windowing` | Available-screen sizing, tracking window operations and draining them before provider disposal | Choose window layout and initiate shutdown |
| `ViewModels` | Observable base with property-change logging and a delegate command | Define view-model state and actions |
| `Icons/SymbolIcon`, `IconLabel` | Font Awesome Free vector rendering, named symbols and inherited theme/font sizing | Choose an action symbol, keep meaningful labels and name the enclosing button |

`ConfirmationResult.Cancelled` is the default, including close-X. Three-way editor save/discard/cancel and authoring-specific dialogs remain application policies. Startup failure views can create shared message controls directly when dependency injection fails.

Each reader story item, editor preview and playtest uses an explicit palette snapshot. Speaker labels resolve their saved colour; each mention resolves its own character independently. Unknown names and escaped mentions remain readable. Renderers perform no database queries. Restart/reopen refreshes saved reader colours; live synchronization is outside scope.

Reader actions provide the single command-availability authority and publish immutable before/after navigation events. Pure story, viewport and recovery policies decide presentation; the coordinator applies offsets/focus after layout. Session-local viewport history uses complete reading frames, preserving distinct cycle and converging-path occurrences, and prunes unreachable snapshots. Manual input, newer requests and shutdown invalidate queued adjustments.

Book selection is tracked by the retiring window lifetime. Replacement runs after that tracked selection completes, allowing the old root to drain and dispose without waiting on itself. Candidate preparation propagates failure and prepared windows initialize once.

The searchable starting-entry picker filters loaded identities. Selecting a start retains the existing configured-start write/rollback policy, which the dialog now discloses.

Font Awesome lives behind `Gamebook.UI.Icons`; apps do not reference the provider directly or contain glyph codes. The provider is registered once when the first shared icon is used, including designers and headless tests. Icons are decorative, nonfocusable and ignore pointer input. The enclosing button retains the action and accessible name; icon-only controls also expose a tooltip. Labels stay visible for ambiguous, destructive and combined actions. Story choices keep their full text.

Use `SymbolIcon` for compact navigation or row controls and `IconLabel` for an icon with text:

```xml
<Button AutomationProperties.Name="Back" ToolTip.Tip="Back (Alt+Left)">
    <icons:SymbolIcon Symbol="Back" />
</Button>
<Button AutomationProperties.Name="Save entry">
    <icons:IconLabel Symbol="Save" Label="Save entry" />
</Button>
```

Declare `xmlns:icons="using:Gamebook.UI.Icons"` in the view. Add new symbol mappings centrally in `IconNames`; avoid setting fixed icon/window dimensions. Font Awesome/Optris attribution is included with app build and publish outputs in `THIRD-PARTY-NOTICES.md`.

See [Font Awesome validation](fontawesome-ui-validation.md) for icon resource, accessibility, keyboard and native checks.

See [reader validation](reader-ux-validation.md) for automated/native evidence and outstanding human acceptance.
