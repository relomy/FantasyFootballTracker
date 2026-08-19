# Fantasy Football Tracker — Design System

The canonical reference for the Fantasy Football Tracker (FFT) visual system. It
describes the product's own design language directly. Where an earlier
Beehiiv-inspired reference was internally inconsistent, this document is the
resolution: the values here win.

## Principles

- **Dark-first.** The dark theme is the designed-for presentation: near-black
  navy surfaces, white primary text, a hot-pink brand accent, and supporting
  mauve/purple tones. The app opens in dark mode.
- **Light is intentional, not an afterthought.** A usable light theme is a
  first-class option; it is derived to keep contrast and semantic meaning intact.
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
  override on `.dark`.
- **Tailwind integration** — `web/tailwind.config.js` maps each token to a
  semantic Tailwind colour (`background`, `foreground`, `card`, `primary`,
  `positive`, …). Existing utility-based components migrate incrementally; no
  component references a raw hex or palette shade for a themed surface.
- **Theme switching** — `ThemeToggle` toggles the `.dark` class and a
  `data-theme` attribute on `<html>`, and persists the choice under the
  `fft-theme` localStorage key (`dark` | `light` | `system`, default `dark`). An
  inline bootstrap in `index.html` applies the resolved theme before first paint
  to avoid a flash.
- **No starter styles.** The Vite starter globals (default body layout, link and
  button colours, automatic `color-scheme`) have been removed. `index.css` is
  gone; `color-scheme` is set deliberately per theme.

## Semantic tokens

| Token | Role |
| --- | --- |
| `background` / `foreground` | App surface and primary text |
| `card` / `card-foreground` | Raised surfaces (player cards, panels) |
| `popover` / `popover-foreground` | Menus, selects, dialogs |
| `primary` / `primary-foreground` | Brand emphasis — hot pink |
| `secondary` / `secondary-foreground` | Supporting mauve/purple |
| `muted` / `muted-foreground` | Subtle fills and secondary text |
| `accent` / `accent-foreground` | Hover/active surfaces |
| `border` / `input` / `ring` | Structure and focus ring |
| `destructive` | System-level errors (not a product state) |
| `positive` | **Adds** — a positive Sleeper market signal |
| `negative` | **Drops** — a negative Sleeper market signal |
| `attention` | **Attention** — stale/degraded data, warnings |

`positive`, `negative`, and `attention` are product-status colours and are
deliberately distinct from the brand palette. They exist to communicate distinct
Sleeper-market and data-quality states and must remain readable on both themes.
`destructive` is reserved for system failures (a failed request), not for the
Drops product state.

## Foundations

- **Typography** — `Inter`, falling back to the system sans stack. Page titles
  `text-3xl font-bold tracking-tight`; section titles `font-semibold`; supporting
  copy `text-sm`/`text-xs text-muted-foreground`. Numeric counts use
  `tabular-nums` so figures align.
- **Radii** — driven by `--radius` (`0.625rem`): `rounded-sm/md/lg` derive from
  it; cards use `rounded-xl`.
- **Spacing** — 4px base scale (Tailwind default). Page sections stack with
  `space-y-6`; card internals use `p-3`/`gap-2`.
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
  surfaces; touch targets follow the shared primitives' default sizing.

## Migration guidance

- New pages consume semantic tokens and shared primitives (`Button`, `Card`,
  `Input`, `Badge`, `Select`, `Dialog`, `Table`). Do not introduce a second local
  component language.
- Reach for `positive`/`negative`/`attention` for product state; reach for
  `primary` for brand emphasis; reach for `destructive` only for system errors.
- Add or change a colour only in `tokens.css`, then expose it through
  `tailwind.config.js`. Never hardcode a themed colour in a component.
