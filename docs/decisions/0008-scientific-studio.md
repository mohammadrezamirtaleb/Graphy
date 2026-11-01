# 0008: Scientific studio visual direction

Status: Accepted

Use navy surfaces, mint primary actions, restrained violet/amber illustration accents,
Segoe UI typography, and rounded controls. Keep scientific plots on their publication
backgrounds. Use native XAML paths for the brand and illustrative signal curves; add
no image assets or dependencies.

Prioritize import, open, and command search in the global header. Preserve New,
undo/redo, repeat, layout, and plotting commands in menus and existing shortcuts.
Provide a persistent Start tab rather than replacing worksheet content with onboarding.
On restored layouts, insert Start only if missing. Opening data or a graph selects its
workspace. This changes presentation and navigation, not project serialization.

Validate welcome actions and narrow-width overflow with STA WPF tests, preserve
shortcut tests, and inspect the running shell before delivery.
