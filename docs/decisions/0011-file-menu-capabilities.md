# Reference File menu and capability states

Status: accepted. Date: 2026-11-02.

Use the supplied desktop File menu as the information architecture. Preserve
Graphy's colors and shared design resources. Route existing operations to their
existing commands and expose currently unavailable workflows as disabled entries
with explanations, rather than adding actions that falsely report success.

New and Export use submenus. Recent Projects invokes the existing project loader
and disables missing paths. Properties uses the existing project inspector.
Close dismisses the active data/figure view and returns to Start while retaining
project objects; it does not discard the project or delete data. Reopening an
object through the explorer restores its view.

This task does not claim implementation of cloud storage, append, printing,
standalone window/template files, desktop batch processing or additional history
registries. Those capabilities require their own tested API and UI workflows.
