# Fantasy Football Tracker — Design System

The canonical reference for the Fantasy Football Tracker (FFT) visual system. It
describes the product's own design language directly. Where an earlier
Beehiiv-inspired reference was internally inconsistent, this document is the
resolution: the values here win.

## Principles

- **Direction D palette.** Green-tinted neutrals with a forest-green (light) /
  mint (dark) accent, ported from prototype D as token values.
- **Dark is designed, not inverted.** It has its own tinted surfaces, a brighter
  accent and lifted status hues. Light, Forest dark and Mocha dark are
  contrast-checked against WCAG AA (4.5:1) by `src/styles/tokens.test.ts`. The app follows the OS theme (System)
  unless the user chose otherwise.
- **Semantic over palette.** Components consume semantic tokens (`bg-card`,
  `text-muted-foreground`, `text-positive`) rather than hardcoded palette
  utilities (`bg-zinc-900`, `text-emerald-600`). Palette values live in exactly
  one place.
- **Colour is never the only signal.** Product states (Adds, Drops, Attention)
  pair colour with text and structure so meaning survives for colour-blind and
  low-vision users.

## Architecture

- **Tokens** — `web/src/styles/tokens.css` is the single source of truth. Colours
  are HSL channel triplets (`"H S% L%"`) so Tailwind can apply alpha via
  `hsl(var(--token) / <alpha>)`. Light values live on `:root`; dark values
  override on `.dark`; an alternative dark palette overrides again on `.theme-mocha`.
- **Tailwind integration** — `web/tailwind.config.js` maps each token to a
  semantic Tailwind colour (`background`, `foreground`, `card`, `primary`,
  `positive`, …). Existing utility-based components migrate incrementally; no
  component references a raw hex or palette shade for a themed surface.
- **Theme switching** — `ThemeToggle` (logic in `src/lib/theme.ts`) toggles the
  `.dark` class, `data-theme` and `color-scheme` on `<html>`, and persists the
  choice under the `fft-theme` localStorage key (`dark` | `light` | `system`,
  default `system` when unset; invalid values fall back to `system`, and nothing is
  written until the user explicitly picks a mode). In `system` mode it follows
  live OS preference changes. An inline bootstrap in `index.html` duplicates the
  read/resolve/apply logic to set the theme before first paint (no flash); keep
  the two in sync (`themeBootstrap.test.ts` fails when they drift).
- **Dark palettes** — a second, independent setting picks which palette dark
  uses: **Forest** (default, the `.dark` block) or **Mocha** (Catppuccin Mocha,
  MIT). It lives under the `fft-dark-palette` key (`forest` | `mocha`; unset or
  invalid reads as Forest). A palette is a CSS class that sits *with* `.dark`,
  never instead of it: Mocha sets `.dark` and `.theme-mocha`, so every `dark:`
  utility still applies, and `.theme-mocha` (declared after `.dark` in
  `tokens.css`) overrides the same semantic tokens. Light ignores the palette,
  and system mode uses it whenever the OS is dark. `THEME_COLORS` and the
  bootstrap carry each palette's `theme-color` (the `--background` value).
  The second radio group in `ThemeToggle` picks the palette.

  To add a palette: define a `.theme-<name>` block in `tokens.css` after `.dark`
  with every token `.dark` defines; add the name to `DarkPalette`, a class and a
  `THEME_COLORS` entry in `theme.ts`, mirror them in the `index.html` bootstrap,
  add an option to `ThemeToggle`, and add its selector to the palette list in
  `tokens.test.ts` so it gets the same contrast checks (including the tinted
  Attention/Serious badges).
- **No starter styles.** The Vite starter globals (default body layout, link and
  button colours, automatic `color-scheme`) have been removed. `index.css` is
  gone; `color-scheme` is set deliberately per theme.

## Semantic tokens

| Token | Role |
| --- | --- |
| `background` / `foreground` | App surface and primary text |
| `card` / `card-foreground` | Raised surfaces (player cards, panels) |
| `popover` / `popover-foreground` | Menus, selects, dialogs |
| `primary` / `primary-foreground` | Brand emphasis — green |
| `secondary` / `secondary-foreground` | Soft accent fill (selected, pills) |
| `muted` / `muted-foreground` | Subtle fills and secondary text |
| `accent` / `accent-foreground` | Hover/active surfaces |
| `border` / `input` / `ring` | Structure and focus ring |
| `destructive` | System-level errors (not a product state) |
| `scrim` | Modal backdrop behind dialogs, used at partial alpha (`bg-scrim/50`) |
| `positive` | **Adds** — a positive Sleeper market signal |
| `negative` | **Drops** — a negative Sleeper market signal |
| `attention` | **Attention** — stale/degraded data, warnings, *warn* injuries, a bye this week |
| `serious` | **Serious** — a *serious* injury: the player won't play |

`positive`, `negative`, `attention`, and `serious` are product-status colours and are
deliberately distinct from the brand palette. They exist to communicate distinct
Sleeper-market, data-quality and injury states and must remain readable on both themes.
`destructive` is reserved for system failures (a failed request), not for the
Drops product state.

Compact status badges share `components/badgeTone.ts`: `BADGE_BASE` (size and shape) and
`BADGE_TONE`, keyed by tone (`attention`, `serious`), not by injury severity.
`InjuryBadge` maps a *warn* severity to `attention` and a *serious* one to `serious`
through `SEVERITY_TONE`. `ByeBadge` shows "BYE" in the `attention` tone for a roster
player on a bye this week: a lineup warning, not an injury. `NameWithBadges` renders a
name followed by both badges. `ByeBadge` and `InjuryBadge` render an undeterminable value
through the shared `UnknownBadge`.

## Foundations

- **Typography** — `Inter`, falling back to the system sans stack. Page titles
  `text-3xl font-bold tracking-tight`; section titles `font-semibold`; supporting
  copy `text-sm`/`text-xs text-muted-foreground`. Numeric counts use
  `tabular-nums` so figures align.
- **Radii** — `--radius` (`0.625rem`) drives `rounded-sm/md/lg`; `--radius-card`
  (`0.875rem`) backs `rounded-card`.
- **Spacing** — 4px base scale: `--space-1..6` and `--space-card` (`p-card`) in
  `tokens.css`. Page sections stack with `space-y-6`.
- **Type tokens** — `--text-xs..xl` back Tailwind's `text-*` sizes and
  `--font-sans` backs `font-sans`.
- **Shadows** — restrained. Cards rely on border + surface contrast; elevation is
  reserved for popovers and dialogs.
- **Motion** — short `transition-colors` on interactive elements only. No
  decorative animation.

## Responsive behaviour

Breakpoint contract from the reference widths: 640, 768, 800, 890, 1024, 1086,
1280, 1284, 1512, 1535, 1536px. Verify composition at these representative
checkpoints:

- **~390px (mobile)** — filters and controls stack and wrap; player cards remain
  readable; activity counts and ownership summaries stay visible.
- **~768px (tablet)** — the Adds/Drops columns may share a row; controls remain
  reachable.
- **~1024px (desktop/tablet)** — Adds and Drops sit side by side (`lg:grid-cols-2`).
- **~1440px (wide desktop)** — content is centred at `max-w-6xl`; space is used
  deliberately rather than stretched.

## Accessibility (practical, not a full audit)

- Every interactive control has a visible focus ring (`ring-ring` with an offset)
  via a global `:focus-visible` rule and per-component rings.
- Filters are labelled controls (`<Label htmlFor>` bound to each Select/Input) so
  they expose accessible names.
- Status is never colour-only: Adds/Drops carry `ADD`/`DROP` text, availability
  carries its label, and degraded data carries an explicit message and icon.
- Text and controls target practical contrast against both dark and light
  surfaces. Touch targets follow "Touch targets" below.

## Touch targets

On a touch screen (`@media (pointer: coarse)`) every control has a hit area of
at least 44x44px. A mouse or trackpad (fine pointer) sees no change. One rule in
`web/src/styles/tailwind.css` does it, so components need no class:

- **Buttons and links** (`button`, `a[href]`, `summary`, and the `button`,
  `radio`, `tab` and `checkbox` roles) get an invisible `::after` hit box centred
  on the control. It grows by half the shortfall on each side, so nothing moves.
- **Text fields** (`input`, `select`, `textarea`) can't hold `::after`, so they
  grow to 44px tall on touch.
- **Links in running text** (inside a `<p>`) are exempt, as WCAG 2.5.5 allows.

Keep the rule working:

- Don't put `overflow-hidden`, `truncate` or `line-clamp-*` on a control, and
  don't give it its own `after:` content. Either one cancels the hit box. Truncate
  an inner `<span>` instead; `touchTargets.test.tsx` fails when a link or button
  in `src/` carries one of these classes.
- A scroll container (`overflow-x-auto`) clips the hit boxes of its children.
  Give it enough padding on touch, as `LeaguePills` does.
- Where neighbours sit closer than 44px, add `pointer-coarse:` spacing (e.g.
  `pointer-coarse:py-3` on list rows). Otherwise the later neighbour wins the
  overlap.

`src/styles/touchTargets.test.tsx` pins the rule and checks that each shared
primitive renders an element it reaches. jsdom has no layout, so rendered sizes
are checked in a browser with touch emulation (#162).

## Migration guidance

- New pages consume semantic tokens and shared primitives (`Button`, `Card`,
  `Input`, `Badge`, `Select`, `Dialog`, `Table`). Do not introduce a second local
  component language.
- `local/no-raw-colour` rejects raw hex and Tailwind palette classes (`docs/TESTING.md`, "Frontend lint rules").
- Reach for `positive`/`negative`/`attention`/`serious` for product state; reach for
  `primary` for brand emphasis; reach for `destructive` only for system errors.
- Add or change a colour only in `tokens.css`, then expose it through
  `tailwind.config.js`. Never hardcode a themed colour in a component.
