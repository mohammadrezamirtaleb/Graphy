# Plotforge Project Format Specification (.pfp)

**Version:** 2.0  
**Status:** Active; schema 1 is read through a built-in migration  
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
  "schemaVersion": 2,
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

## Schema 2 storage details

Schema 2 preserves workbook/sheet/column identities, column modification versions,
project variables/settings, designations, masks, and column user parameters.
`StorageKind` distinguishes `Double`, `Int64`, `Boolean`, `DateTime`, `Text`,
`FormulaDouble`, and `MirrorDouble`. Double/Int64 buffers use eight-byte values
on the supported little-endian Windows targets. Booleans use one byte per value.
DateTimes store `DateTime.ToBinary()` Int64 values. Text buffers contain UTF-8 JSON
string arrays. Formula doubles retain formula, recalc mode, and evaluated values.
Mirror doubles retain a source GUID and are reconstructed as zero-copy references.

Schema 1 has a built-in 1→2 migration: absent schema-2 fields retain legacy native
Double storage semantics. It cannot recover data that old writers never stored.
Future schema versions, invalid storage kinds, mismatched buffer lengths, missing
mirror sources, and invalid mask rows are rejected. ZIP metadata accepts a UTF-8 BOM.

The current implementation writes `manifest.json`, `project.json`, and `data/*.bin`.
The `audit.log`, `results/`, and `assets/` locations above are reserved architecture
locations rather than a claim that all object types are currently persisted.

Analysis recipes/results are stored in the versioned project setting
`Plotforge.Analyses.v1`. Smart Formula source GUIDs and expressions use column
user-parameter keys `Plotforge.SmartSource.v1` and `Plotforge.SmartRule.v1`.
The API validates identities and cycles before attaching restored text dependencies.

Migration registrations must advance from a nonnegative version to a strictly
higher version. Migration requests reject downgrades and chains that overshoot
the requested target; a migration may not loop at the same version.

Before any archive/folder output is written, the complete folder hierarchy is
validated. Unsupported project objects (including GraphModel) cause an explicit
NotSupportedException. They are not silently omitted. This is a preservation guard,
not graph serialization; no schema fields or schema version change is introduced.
