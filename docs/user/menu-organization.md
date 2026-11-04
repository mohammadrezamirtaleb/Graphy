# Menu organization

Graphy groups commands by user task. Menus retain the existing orange/gray palette and rounded, borderless surfaces. Available actions use the existing command bindings and their existing availability rules.

| Menu | Current purpose |
| --- | --- |
| File / Edit / View / Data | Project files, editing, navigation and snapshot imports. Previously documented connector limitations still apply. |
| Plot | Discover graph types and create figures through the gallery and plot setup. |
| Column | Open formula-from-examples or apply the current formula from the data workspace formula bar. |
| Analysis | Open Analysis Studio for calculations, fits and transforms. |
| Statistics | Open Analysis Studio with descriptive statistics initially selected. This is the same studio, not a separate statistics engine. |
| Format | Graph properties and multi-panel arrangement. |
| Tools | Search commands and repeat the last repeatable action. |
| Preferences | Switch the existing light/dark theme. |
| Window | Focus Project Browser or restore the default dock layout. |
| Help | Tour, samples and application information. |

Formula discovery moved from Analysis to Column. Theme switching and layout reset moved from View to Preferences and Window. Existing keyboard shortcuts remain available. Plot retains its graph-formatting shortcuts for compatibility.

## Needs assessment and next delivery order

The OriginPro reference is an information-architecture reference, not a promise that every Origin feature is available in Graphy.

1. **Worksheet:** implement and expose API-backed, undoable row/column insert/delete, sorting and filtering with selection-preservation tests before adding a separate menu. Importing a workbook alone does not justify an empty Worksheet menu.
2. **Restructure:** add API-backed transpose, pivot/unpivot and merge workflows with data-type and missing-value tests. Keep this separate only when these workflows exist.
3. **Connectivity:** retain connection entry points under Data; a separate menu needs source metadata, credential handling and a working refresh lifecycle. Snapshot CSV/XLSX imports are not live connections.
4. **Preferences expansion:** add persisted settings when actual settings beyond theme switching exist.
5. **Statistics expansion:** add direct operation-specific entries only when they open the correct configured operation; do not label a generic dialog as a specific statistical test.

These are proposed next tasks, not completed capabilities. No new dependency or project-file schema is introduced by this navigation change.
