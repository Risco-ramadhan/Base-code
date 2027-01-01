# Design System — Anti-Slop Enterprise Guidelines

## Aesthetic Direction
**Calm, Border-First Enterprise Workspace** (inspired by Linear, Stripe Dashboard, and IBM Carbon).
Prioritize scannability, data clarity, quiet surfaces, and crisp 1px borders over decorative gradients, heavy shadows, or saturated neon colors.

## Typography
- **UI Sans**: `IBM Plex Sans` (400, 500, 600, 700)
- **Identifier Mono**: `IBM Plex Mono` (400, 500) — reserved for document numbers (`PR-2026-...`), client codes, entity IDs, timestamps in audit tables, and JSON diffs.
- **Numeric alignment**: Always apply `font-variant-numeric: tabular-nums` on KPIs, currency amounts, counts, and table numbers.

## Surfaces & Borders
- **Light Mode**: canvas `#F7F7F8`, surface `#FFFFFF`, border `rgba(24, 24, 27, 0.10)`, text `#18181B`, muted `#71717A`.
- **Dark Mode**: canvas `#0E1014`, surface `#151820`, border `rgba(244, 244, 245, 0.10)`, text `#F4F4F5`, muted `#9CA3AF`.
- **Elevation**: Cards and bars are flat (`elevation: 0`) separated by `1px solid` borders. Reserve subtle shadow strictly for overlays, dialogs, and popovers.
- **Multi-Client Branding**: Dynamic `PrimaryColor` from `appsettings.Client.json` stays supported via Vuetify's `primary` theme token.

## Status Colors (Muted, Accessible)
- Success: `#15803D`
- Warning: `#B45309`
- Error: `#B91C1C`
- Info: `#0369A1`
- Neutral / Draft: `#52525B`

## Explicit Anti-Slop Rules
1. **No neon defaults**: Never introduce `#8C57FF`, `#56CA00`, or glowing drop shadows on nav items or buttons.
2. **No gradient pills**: Active sidebar items use a flat subtle tint and a crisp `2px`–`3px` left accent indicator.
3. **No boxed-icon KPI soup**: Group summary KPIs inside a single hairline-divided strip rather than 4–5 separate cards with colored icon squares.
4. **No pill soup**: Use small `6px` dot-indicator status badges (`.eb-status-badge`) instead of chunky full-pill chips with leading icons.
5. **No emojis in UI headings or greetings**.
6. **No technical leaks in business UI**: Keep DB providers, ORM names, and DI installer details inside the admin-only Client Profile view — never in the login card, sidebar bottom, or footer.
7. **Real loading states**: Use skeleton loaders (`v-skeleton-loader`) instead of `'...'` placeholders.
8. **Consistent page headers**: Every page opens with a quiet `.eb-page-header` (title + single-line description left, primary action right).
