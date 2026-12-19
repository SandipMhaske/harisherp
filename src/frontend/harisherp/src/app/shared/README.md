# Shared UI

Reusable presentational pieces belong here: data tables, form shells, empty states, badges, and page headers.

Rules:
- No feature-specific API calls.
- No business rules; receive data through `@Input()` and emit intent through `@Output()`.
- Import shared components into features; never import one feature into another.
- Keep the global design tokens in `src/styles.css` and use them instead of new hard-coded colors.
