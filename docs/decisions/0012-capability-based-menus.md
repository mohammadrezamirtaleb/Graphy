# ADR 0012: Capability-based desktop menus

Status: Accepted

## Context
The requested OriginPro menu bar includes independent worksheet, restructuring and connectivity workflows that Graphy does not yet expose completely. Copying every heading would make unavailable functionality appear implemented.

## Decision
Add Column, Statistics, Format, Tools, Preferences and Window using existing commands. Statistics opens the selected existing operation using a typed command parameter; no separate numerical implementation is introduced. Move formula discovery to Column and theme/layout actions to Preferences/Window. Preserve Plot formatting shortcuts. Defer Worksheet, Restructure and separate Connectivity menus until their underlying workflows exist. Document delivery prerequisites in the user guide.

## Consequences
Navigation improves without introducing data mutations, a new numerical implementation, dependencies or schema changes. Some commands remain accessible from multiple appropriate contexts. Future menu growth must be backed by executable commands and behavior tests.
