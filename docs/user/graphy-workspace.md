# Graphy research studio

Graphy is the current desktop product name. Existing `.pfp` projects, settings,
autosave recovery locations and `Pf.*` API names remain compatible.

The workspace uses orange (`#FB8500`) actions with light gray (`#F8F9FA`) or
dark gray (`#495057`) backgrounds, rounded panels and
stroke-free controls. Use the Start, Data workspace and Figure canvas tabs to
switch contexts. The project explorer, inspector and activity/console panes
retain their own tabs. Selecting a sample opens its figure automatically.

Press Ctrl+K to search actions, Ctrl+Shift+A for Analysis Studio, Ctrl+I to import,
and F1 for the tour. Tab navigates controls; focused inputs change surface color.
Dropdowns support arrow keys and keyboard text entry where editable.

The visual redesign does not add the proposed analysis-branch, evidence-map or
figure-preflight features. Their scope and acceptance gates are documented in
`docs/product/graphy-vs-originpro.md`.

Choose **View → Toggle Light/Dark Theme** to switch modes. The preference persists
across launches. Secondary surfaces use coordinated gray tones; text accents use
contrast-adjusted orange while primary action fills retain exactly `#FB8500`.

The inspector shows selection guidance until an object is selected. Its title and
style actions occupy separate rows; use **Filter properties…** to search the
two-column Property/Value table. Clearing selection restores the guidance view.

The worksheet and its cell editor follow the selected theme. The palette updates
without recreating the worksheet or changing its data and selection.

Start keeps import, open and sample actions visible in a compact workspace. Pane
labels appear at the top, and explorer object types are available as tooltips.
The empty figure workspace provides **Create a figure…** instead of inactive tools.
Worksheet floating-point values display up to eight significant digits for
readability; editing and copying retain the original full-precision values.
Analysis Studio reveals fields relevant to the selected operation and preserves
parameters when source columns change. Saved results appear after the first save.

Double-click **Run Graphy.bat** in the repository folder to launch the Release
build from any working directory. If no build exists, the launcher builds it
first using the .NET 10 SDK (user-local installation preferred, then PATH).
Existing builds start immediately; rebuild after source changes to update them.

Selection statistics in the status bar always describe the active worksheet.
Reopening a sheet does not duplicate updates; inactive sheets do not change them.

Invalid numeric cell input remains in the editor with correction guidance; use a
period as the decimal separator or press Escape to cancel. This editor currently
supports existing native double cells. Unsupported cells display a read-only
explanation. Switching worksheets cancels a pending edit, and accepted desktop
cell edits use the API's shared Undo/audit stream. Inspector errors retain the
last accepted value, and Undo/Redo refreshes the inspector. After saving the first
analysis result, its history selector becomes available immediately.

**Project saving limitation:** the current project format does not serialize graph
objects. A project containing unsupported objects is now rejected before writing
instead of silently dropping them. The status bar explains the failure and an
existing saved project remains intact. Use figure export for standalone graph
output; this does not provide an editable graph-project round trip.

The Activity log keeps time and level compact while the message column fills the
pane. Hover a truncated message to read its full text, or copy the selected row.
