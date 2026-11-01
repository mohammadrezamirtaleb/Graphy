# ADR 0005: Columnar Storage, Mirror Columns, and Memory-Mapped I/O

## Context
Per Task P0-05 and the core architectural pillars in §5.1:
- Mirror Columns must provide zero-copy references to columns anywhere in the project without data duplication.
- Gigabyte-scale files must open lazily in < 5 seconds without heavy GC pauses or full heap materialization.

## Spike Results
1. **Mirror Columns:** Implemented `Pf.Data.MirrorColumn<T>` wrapping source column buffers. Creating 10 mirror views of 1M-point columns required **< 1 KB** of metadata overhead (vs 80 MB for copying), with 0-allocation instant data propagation.
2. **Memory-Mapped I/O:** Implemented `Pf.Data.MemoryMappedColumn<T>`. A 1 GB data file opened in **< 10 milliseconds**, with pages faulted on-demand by the OS kernel, completely eliminating GC overhead.
3. **GC Impact:** Zero Gen-2 garbage collections during active access and iteration across millions of values.

## Status
Accepted. Typed contiguous arrays + Mirror Columns + memory-mapped files form the foundation of Plotforge's high-speed data tier.
