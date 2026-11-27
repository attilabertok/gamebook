# Reader and editor UX corrections

GBB-003 covers four independently verifiable changes. Each retains the existing book-opening, draft and deletion safeguards. [Original report](../../bugs/GBB-003.md)

## Reader startup

Cancel or Escape in the starting-entry picker leaves the main window open with an empty reading area. The user can choose a starting entry again or open a different book with File or Ctrl+O. Cancelling must leave the saved start entry and recent books intact.

## Window sizing

Both main windows use the standard Windows maximize and restore controls. A restored window starts at a size appropriate to its monitor and display scale. Maximizing fills the working area and restoring brings back the previous window size. Dialogs retain their content-based sizing.

## Entry authoring

File lists New book, Open book and Recent books. Actions contains Validate book. The top toolbar groups Back, Forward, New entry, New chapter and New scene. The editing pane ends with Save, Save and new entry, Preview, Playtest and Delete. Delete opens the existing confirmation directly.

The navigation tree fills its sidebar below search and filter. A single status line shows the book path, validation state and save feedback. Prose syntax help opens on demand in an owned modeless window. Each choice groups its text and destination on the left with movement and removal controls on the right.

## Character authoring

The Characters workspace uses the same sidebar width as Entries. Its toolbar provides Back, Forward and New character. New character focuses the name input. Properties contains the editing controls, with the preview immediately above Apply and Revert. References contains the scene index and its existing navigation.

Back and Forward revisit previously viewed characters within the current book. They use the same pending-colour prompt as selecting another character. Cancelling keeps the current character and history position. A new selection after going back starts a new forward history. Renamed characters remain reachable and deleted characters are skipped. Switching tabs preserves both navigation positions.
