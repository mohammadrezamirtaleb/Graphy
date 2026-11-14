# File menu

Graphy's File menu follows the requested desktop layout, retaining its existing
orange/gray design. Entries that have no desktop implementation are disabled and
explain their status in tooltips; they do not pretend to complete an operation.

## Available actions

- **New**: project (Ctrl+N), graph setup, CSV/TXT import (Ctrl+I), Excel import.
- **Sample Projects…**: spectroscopy, sensor kinetics and dose-response samples.
- **Open…** (Ctrl+O), **Save Project** (Ctrl+S), **Save Project As…** (Ctrl+Shift+S).
- **Close** (Ctrl+W): dismiss the selected data/figure view and return to Start.
  Project objects remain intact and can be selected again in the explorer.
- **Export**: graph figure export (Ctrl+E) and clipboard copy (Ctrl+Shift+C), enabled
  when a graph is active.
- **Recent Projects**: existing project paths are actionable; missing paths are
  disabled. The submenu is disabled when history is empty.
- **Properties…**: show current-project properties in the Inspector.
- **Exit**: close Graphy.

## Visible but unavailable

Cloud open/save, project append, standalone editable window files, template file
saving, workbook analysis-template files, desktop batch processing, printing,
print preview, page setup, and export/book/graph file history are not implemented
in this desktop workflow. Their menu entries are disabled with explanations.
For printable output, export a graph to PDF and print it from a PDF viewer.

The existing project-save guard still applies: graphs do not yet round-trip in
project files. Save reports this limitation rather than silently omitting them.

Menus use rounded, stroke-free popup surfaces with quiet row highlights and
spacing between groups. Long menus scroll within the popup; nested menus open
to the side. Existing gray/orange theme colors are unchanged.


An asterisk in the title bar marks unsaved project edits. When closing Graphy or switching projects, choose Yes to save, No to continue without saving, or Cancel to stay. A canceled or failed save keeps the current project open. Recovered projects are saved to a path you select, and their recovery files are retained until you save successfully.

Graphy attempts to save a recovery snapshot every two minutes while a project has edits. Use **File → Recover Project** to open a snapshot found when Graphy started.
