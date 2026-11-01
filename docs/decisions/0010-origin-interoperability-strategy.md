# 0010. Origin Interoperability Legal and Technical Strategy

## Context
Plotforge targets scientific and engineering users migrating from OriginLab Origin / OriginPro. Users possess legacy projects (`.opj` binary format and modern `.opju` zipped XML/binary format).
However:
1. Origin's `.opj` format is proprietary. The open-source `liborigin` library is licensed under GPL-2.0 or later. Plotforge is licensed under Apache-2.0 (permissive). Direct linking with GPL code in Plotforge is legally impermissible under our licensing requirements (rule 8 in `AGENTS.md`).
2. Origin's modern `.opju` format is a proprietary archive structure with undocumented binary stream variants across versions (2018-2026b). There are no stable open-source parsers.
3. Attempting to reverse engineer undocumented formats introduces fragile parsing and crash risks.

## Decision
We adopt a multi-tier, legal-first and crash-safe approach:

1. **Origin Open Folder Export (Primary, Zero-Risk Path):**
   - We distribute an official LabTalk script (`export_to_plotforge.ogs`) that users run natively inside Origin.
   - The script iterates through the active project's workbooks, columns (with Long Names, Units, Comments, Formats), and graph layers, exporting them into an open directory containing standardized CSV files and `project_manifest.json`.
   - Plotforge provides a robust, native `OriginFolderImporter` to import this folder directly with 100% fidelity.

2. **Out-of-Process Converter Pattern for Legacy `.opj` (Optional Escape Hatch):**
   - For users with standalone `.opj` files and no Origin installation, conversion is handled via an optional, out-of-process CLI tool (e.g., based on `liborigin` or `Ropj`) executed across process boundaries (IPC / CLI), ensuring Plotforge's Apache-2.0 codebase remains untainted.

3. **Defensive Parsing & Fuzz Testing:**
   - Any Origin import parser must handle corrupt, truncated, or unknown streams with strict bounds checking, never crashing or corrupting application state.
