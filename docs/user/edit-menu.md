# Edit menu

The menu follows the requested desktop grouping while keeping Graphy's existing
borderless menus and gray/orange palette.

- **Undo / Cannot undo** (Ctrl+Z) and **Redo** (Ctrl+Y) reflect command history.
- **Cut** (Ctrl+X) operates on selected text in a focused editor.
- **Copy** offers focused text/worksheet cells (Ctrl+C) or a graph figure.
- **Paste** (Ctrl+V) routes to the focused text editor or worksheet. Desktop
  worksheet paste uses the session API and shared command/audit stream. Paste numbers with a decimal point into editable numeric columns. Empty cells stay missing, and an unsupported value or column rejects the whole paste.
- **Select…** (Ctrl+A) selects all in the focused editor or worksheet. This is
  currently select-all, not a custom range-selection dialog.
- **Clear** (Delete) clears selected text where the focused editor supports it;
  worksheet range clearing is not exposed by this menu.
- **Project Browser…** (F3) focuses the existing Project Explorer.

Insert-mode/transposed/link/special paste, structural insert/delete, link or
operation removal, Find in Sheets, Replace and Go to are visible but disabled
with explanatory tooltips until their desktop workflows are implemented.
Repeat Last Action remains available through Ctrl+Backspace and command search.
