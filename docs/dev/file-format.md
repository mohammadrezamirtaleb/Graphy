# Plotforge Project Format Specification (.pfp)

**Version:** 1.0  
**Status:** Stable  
**MIME Type:** `application/x-plotforge-project`

---

## 1. Container Overview
A Plotforge Project (`.pfp`) is a standard ZIP archive with uncompressed or Deflate-compressed entries. It is designed to be self-contained, reproducible, human-inspectable, and safe against archive attacks.

For Git workflows and version control, Plotforge also supports **Folder Mode** (`.pfp.d/`), which stores the exact same unzipped directory hierarchy directly on disk.

```
project.pfp (or project.pfp.d/)
 ├── manifest.json       # Format metadata, schema version, app version, timestamps
 ├── project.json        # Hierarchical object tree: folders, workbooks, sheets, columns
 ├── data/               # Column data buffers (Arrow IPC / typed binary streams)
 │    ├── col_guid1.bin
 │    └── col_guid2.bin
 ├── audit.log           # Cryptographically hash-chained audit log
 ├── results/            # Persisted fitting and analysis reports
 └── assets/             # Embedded images, notes, templates
```

---

## 2. Manifest (`manifest.json`)
The manifest contains root metadata and schema versioning:

```json
{
  "format": "PlotforgeProject",
  "schemaVersion": 1,
  "appVersion": "0.1.0",
  "title": "Kinetics Experiment Run 4",
  "createdUtc": "2026-10-31T20:00:00Z",
  "modifiedUtc": "2026-10-31T22:30:00Z"
}
```

---

## 3. Security Requirements
All Plotforge project loaders must enforce the following security constraints:
1. **Zip-Slip Prevention:** Entries must never contain path traversal components (`..`, absolute drive paths). Destination paths must be verified to reside inside the extraction root.
2. **Zip-Bomb Prevention:** Decompression ratio is restricted to at most 100:1, with an absolute uncompressed budget limit (default 2 GB per project).
3. **Graceful Error Handling:** Truncated or corrupt archives must throw `InvalidDataException` with actionable messages and never crash the process.
4. **Atomic Writes:** All save operations write to an adjacent temporary file (`.pfp.tmp`) and replace the target file atomically to prevent project corruption during sudden power loss or process termination.
