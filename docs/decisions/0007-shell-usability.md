# 0007: Refine the existing desktop shell incrementally

Status: Accepted

The roadmap spans multiple future releases. Current work prioritizes reproducible
shell defects: advertised shortcuts, clipped graph tools, and ambiguous empty
command search. Preserve the existing WPF/API architecture and dependencies.

Use window bindings for graph dialogs and export. Scope numeric tool shortcuts to
the focused graph so worksheet and console input retain their own behavior. Wrap
graph tools rather than hiding them behind horizontal scrolling. Keep search open
when a previously selected command becomes unavailable.

Validate shortcut declarations and wrapping in markup regression tests; validate
palette state transitions in view-model tests. This increment does not mark any
unfinished analysis or release milestone complete.
