# Graphy visual identity and rounded surfaces

Status: accepted. Date: 2026-11-01.

The visible product name is Graphy. Preserve existing Pf.* assemblies, API names,
project formats, settings and recovery paths for compatibility.

Use the user-specified orange `#FB8500`, light gray `#F8F9FA` and dark gray
`#495057` palette with a 4/8 px spacing rhythm. Secondary surfaces use matching
gray shades; text accents adjust orange luminance for readability. Theme tokens
resolve dynamically, including dialogs opened after the persisted mode is loaded. Panels and controls use 10–14 px radii, with no decorative stroke.
Hierarchy comes from spacing and surface color. Keyboard focus uses a surface
change or opacity, retaining keyboard navigation and editable control parts.

WPF Border remains an internal layout primitive to implement rounded surfaces;
it draws no outline. This interprets the request to avoid borders while retaining
rounded rectangles. No new dependencies or external fonts are introduced.

Legacy dialogs consume the same resources. Explicit docking pane templates retain
model selection bindings, native draggable header controls and actual document
content while replacing the default pane outlines. Floating and auto-hide docking
surfaces remain integration boundaries for further visual regression coverage. Scientific graph axes and marks retain their data semantics.
