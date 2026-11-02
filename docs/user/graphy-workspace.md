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
