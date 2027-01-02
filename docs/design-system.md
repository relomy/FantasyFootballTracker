# Fantasy Football Tracker — Design System

The canonical reference for the Fantasy Football Tracker (FFT) visual system.

## Principles

- **One meaning per colour**, always paired with text, so meaning survives for colour-blind and
  low-vision users. Controls are neutral: they never use a signal colour.
- **Dark is designed, not inverted.** Light and Dark each have their own values, both
  contrast-checked by `src/styles/tokens.test.ts` (text 4.5:1, outlines 3:1). The app follows the
  OS theme (System) unless the user chose otherwise.
- **Semantic over palette.** Components consume semantic tokens (`bg-card`,
  `text-muted-foreground`, `text-being-added`), never hex or palette shades.
- **Unknown, empty, zero and failed never look alike.** A failed read says so.

## Architecture

- **Tokens** — `web/src/styles/tokens.css` is the single source of truth. Colours
  are HSL channel triplets (`"H S% L%"`) so Tailwind can apply alpha via
  `hsl(var(--token) / <alpha>)`. Light values live on `:root`; dark values
  override on `.dark`.
- **Tailwind integration** — `web/tailwind.config.js` maps each colour token to a
  semantic Tailwind colour (`background`, `foreground`, `card`, `primary`,
  `add-now`, …). `local/no-raw-colour` rejects raw hex and palette classes
  (`docs/TESTING.md`, "Frontend lint rules"). Add or change a colour only in
  `tokens.css`, then expose it through the config.
- **Primitives** — `components/ui` holds `Button`, `Card`, `Alert` and `Skeleton`.
  Don't start a second local component language.
- **Theme switching** — `ThemeToggle` (logic in `src/lib/theme.ts`) toggles the
  `.dark` class, `data-theme` and `color-scheme` on `<html>`, and persists the
  choice under the `fft-theme` localStorage key (`dark` | `light` | `system`,
  default `system` when unset or invalid; nothing is written until the user picks a
  mode). In `system` mode it follows live OS preference changes. An inline bootstrap
  in `index.html` repeats the logic to set the theme before first paint; keep the
  two in sync (`themeBootstrap.test.ts` fails when they drift). `THEME_COLORS` and
  the bootstrap carry each theme's `theme-color` (the `--background` value).

## Signal tokens

Each has exactly one meaning. A `-cell` pair is the filled form (grid cells, pills):
`bg-<name>-cell text-<name>-cell-foreground`. The plain token is coloured text.

| Token                     | Its one meaning                                                                                         |
| ------------------------- | ------------------------------------------------------------------------------------------------------- |
| `cant-play`               | A player can't play (Out, IR, suspended, ...)                                                           |
| `add-now`, `add-now-cell` | A free agent: add now. The only green                                                                   |
| `wait`, `wait-cell`       | On waivers, questionable, doubtful or on bye; a pending claim                                           |
| `being-added`             | Being added on Sleeper (market counts and league moves)                                                 |
| `being-dropped`           | Being dropped on Sleeper (market counts and league moves)                                               |
| `yours`, `yours-cell`     | On your Viewing-as team                                                                                 |
| `unchecked`               | Couldn't be checked, failed or stale: a dashed outline (`border-dashed border-unchecked`), never a fill |

Failed requests have no red of their own: they use the `unchecked` outline and say what failed
(`CouldntCheck`). The one tint is the Can't play pill, `bg-cant-play/10 text-cant-play`.
League marks and positions carry no colour; their text identifies them.

## Surface, text and control tokens

| Token                                                    | Its one meaning                                                                |
| -------------------------------------------------------- | ------------------------------------------------------------------------------ |
| `background`                                             | The page                                                                       |
| `raised`                                                 | The navigation bar                                                             |
| `card` / `card-foreground`                               | Cards and panels                                                               |
| `popover` / `popover-foreground`                         | Menus                                                                          |
| `heading`                                                | Headings (applied to `h1`-`h3`)                                                |
| `foreground`                                             | Text                                                                           |
| `muted-foreground`                                       | Quiet text                                                                     |
| `primary` / `primary-foreground`                         | A selected chip, tab or segment, and the main button: the text colour inverted |
| `secondary`, `muted`, `accent` (and their `-foreground`) | Neutral control fill (the shadcn primitives' three names for it)               |
| `border` / `input` / `ring`                              | Dividers, field edges, focus ring                                              |

## Your team

Starters are names with a 4px NFL team colour stripe, the bench is one line per position, and IR
spots and unknown lineup spots have their own lines. The stripe colours are data about the teams
(`lib/nflTeamColors.ts`, exempt from `local/no-raw-colour`), never theme tokens. They are decoration:
the team code is always written beside them. No NFL team gets a neutral stripe and "no NFL team".
Add and drop counts are 24 hours, else 7 days marked "wk".

What needs you comes before the team: "Fix your lineup" (a starter can't play or is on a bye),
"Check your lineup" (questionable, doubtful or not checked) or "No injuries in your lineup", then
"Others are dropping". `lib/lineupAttention.ts` holds the rule. A player who needs a decision gets a
photo card. Behind the photo is a wash of the NFL team colour (`lib/teamWash.ts`), decoration that
fades out so the text stays at 4.5:1; no team means a plain card. A card with something that couldn't
be read has the dashed outline. Mock-data mode shows initials and asks Sleeper for no image.

Below it, **Around the league** has underlined tabs: Standings (records, with a points bar behind
each name and yours in `yours-cell`), This week (your matchup), Playoffs (only once the playoffs
start, or when they couldn't be read) and Moves. A standings row opens that team.

**Playoffs** reads when opened and on Refresh, never on its own. The bracket is one column per round,
earliest left, under a line naming the champion once the
final has a winner (`yours` when it is you); up to three fit 360px, a longer one scrolls inside its own box. A box holds a row per
team: seed (left out when not known) and score (or "Bye") above the name in `type-cell`. Losers are quiet and unbolded, your
row is filled `yours-cell` and marked "You". Lines join each game to the games that feed it, in
`input`, and `yours` along your path; they are decoration, and each round is a list that says byes
and winners in words. Under it, a `yours-cell` button opens This week while you play, and "Other
playoff games" lists the placement games as cards, yours filled.

**This week** pairs starters by position. Where scores are offered, each team's score sits
under its name in `type-title`, two decimals, or "–" read as "No score yet"; nothing marks who is
ahead. Above the names, the week and "Scores from" time sit beside Refresh, as in Playoffs: scores
read when the tab opens and on Refresh, and a failed refresh keeps what is on screen. Under a
starter with a Defense rank it says "vs DAL", adding **Easy** (25th to 32nd, `add-now`) or **Tough**
(1st to 8th, `heading`), both semibold, so the word carries it; injury and bye notes are separate.
Such a row is one button, at least 44px, with a chevron by the position, and opens each player's
rank and points allowed under it. A row with no rank is not a button. A missing number drops only
its own words.

## Type

Archivo variable, self-hosted from `@fontsource-variable/archivo` with its width axis; nothing is
loaded from another site. Body is 15px/1.4 with tabular figures. Use these styles:

| Style                           | Use                                            |
| ------------------------------- | ---------------------------------------------- |
| `type-title`                    | Screen and section headings (condensed)        |
| `type-name`                     | A player or team name that leads a row or card |
| `type-number`                   | A headline count (condensed)                   |
| `type-cell`                     | A name in a tight grid cell (most condensed)   |
| (body)                          | Everything else                                |
| `text-sm text-muted-foreground` | Quiet supporting text                          |

Don't use `font-mono`; figures already line up.

## Foundations

- **Radii** — `--radius` (`0.625rem`) drives `rounded-sm/md/lg`.
- **Type tokens** — `--text-xs..xl` back Tailwind's `text-*` sizes and
  `--font-sans` backs `font-sans`.
- **Shadows** — restrained. Cards rely on border and surface contrast; elevation is
  for menus.
- **Motion** — short `transition-colors` on controls and a pulse on loading
  placeholders. No decorative animation.
- **Width** — content is at most 1140px and centred. Phone layouts stack; Home, the
  player page and Market's side panel split from 1024px.

## Market

- **Tabs**: Waiver ranks, Rising, Falling, underlined; Market opens on Waiver ranks. League chips
  ("All" and short codes, each named in full for screen readers) apply to every tab.
- **Waiver ranks grid**: one Expert panel at a time, one column per position. A cell is filled
  `add-now-cell`, `wait-cell` or `yours-cell`, dashed `unchecked` when a league couldn't be checked
  or the player wasn't matched, and muted when taken or with no slot. With every league in view it
  takes the first of: add now, on waivers, yours, couldn't check, taken, no slot. A key names each
  colour. The second line is rank, injury code and waiver day; the accessible name says the full
  name, rank and state.
- **Player details** (`PlayerDetailsCard`): choosing a cell opens them, choosing it again or Escape
  closes them; one is open and its cell is outlined `heading`. Below 1024px they sit full width
  under the cell's row, from 1024px in a panel beside the grid that stays in view. Rows: each league
  in view as status words, the Next matchup, FAAB (0–0 reads "bidding nothing"), the other panel's
  own rank, the drop hint ("To fit"), then add-page buttons for leagues where the player can be
  added, the expert's note and the panel's page. A row with nothing to say is left out; a failed
  read says it couldn't be checked. The Next matchup row is labelled "This week", "Next week" or,
  with a bye first, "Week 9"; it reads "vs DAL · Easy" (This week's words and tones), then the rank
  sentence. A failed read is labelled "Matchup". The card never waits for it.
- **Drop hint**: at most one per league, a bench player on the Viewing-as team in Sleeper's most
  dropped, ranked by the 7d count, then anyone only in the 24h list; never a starter or anyone in an IR spot or with IR status.
- **Stale Expert rank**: its own position list is stale. Dashed, "(may be out of date)", on the
  player page and details, player rows, Your team and "Others are dropping"; Waiver ranks cells rely
  on the view's notice. A drop hint's "Still ranked" is marked when only stale ranks say so.
- **One open row**: a screen shows one row's or cell's details at a time. Escape closes them and
  returns focus; with the theme menu open it closes only the menu.
- **No team picked**: a league in view is named above the grid with a link to pick one.
- **Long names** wrap or use a narrower face; they are never cut off.
- **Player rows** (`PlayerRows`; Rising, Falling and Home): name, position and NFL team, injury
  word, `ExpertRanksLine` and league chips. A list with heat adds the count and a bar. A bar in `being-added` (from the left) or
  `being-dropped` (from the right) with a faint glow is decoration, scaled to the largest count on
  the tab across both lists. Chips say where the player can be got (`add-now`, or `wait` with the
  waiver day) on Rising and Home and where they are yours (neutral) on Falling and Your players on
  the move. Light fills an `add-now` or `wait` chip with its `-cell` pair, Dark with a 15% tint; a league that couldn't be
  checked is dashed. Choosing a row opens player details under it, as in the grid.
- **Rising** splits into "You could add" and the rest; **Falling** into "On your teams" and the
  rest. The rest is a two-column list of links, eight then "Show all N". It says "Couldn't check"
  or "No slot in your leagues" rather than leaving a player unexplained. The 4h, 24h and 7d
  lookback sits with the league chips; both choices survive switching tabs.
- **Missing ranks** say why: "Didn't load" (dashed), "Not out yet", "None ranked". Old ranks sit
  under a dashed notice with "Try again".
- From 1024px the grid leaves 400px at its right for player details.

## Home

The first screen, across every configured league. A top line gives the NFL week (left out when no
read names it) and today's date; on phones both sit at its left and the theme menu at its right.

- **Injury line**, under the date: injuries to your starters that are new, or worse, since this
  device last saw them (`lib/injuryNews.ts`). It covers every league with a picked team, whatever
  the league chip says. One row per player links to that team, three at most, then "and N more",
  which shows the rest; the status word takes the injury's colour. With nothing new it is one
  line. Injured starters with nothing to compare with (a first visit) are counted instead. A league that couldn't be checked is named, dashed, and never
  counted as having no news.
- **Worth adding**: players open in a league in view, most added on Sleeper in 24h first, six at
  most, as player rows with heat. A cut list ends "Top 6 of N". League chips ("All" and short codes) narrow every list, and a
  league whose team couldn't be read has a dashed chip. A key names the two chip colours.
- **Ranked by both experts, quiet on Sleeper**: open in a league in view, ranked by both Expert
  panels and not among today's adds, five at most ("Top 5 of N" when cut), as player rows without heat. The default panel's
  position rank orders them, and a line under the heading says so; ranks are never combined. A
  source that failed or isn't published replaces the list with one dashed line naming it. Without
  today's adds, neither list claims anything. "See everyone in Market" follows.
- **Your players on the move**: your players in Sleeper's top 100 over 24h, drops then adds, never
  netted, biggest first, on one bar scale, with age. Five of each, then "Show all N". It only says
  none are moving when everything was checked.
- A league with no picked team is named with a link to pick one. When no league has one, that
  sentence replaces the injury line and the moves section is left out.
- From 1024px Worth adding is on the left, the other two on the right.

## Navigation

One `header` (`app/App.tsx`) holds the destinations: Home, Teams, Market, Players, each an icon and a
label. The app opens on Home.

- **Below 768px** it is a bar stuck to the bottom of the screen, on `raised`, padded for the home
  indicator. It is sticky, so it never covers the end of a page. The current destination is in
  `heading`.
- **From 768px** it is a bar at the top, content-wide, with the theme menu at its right. The current
  destination sits on `card`.
- **The theme menu** is one icon button that opens Light, Dark, System. On phones it sits at the
  right of Home's top line.
- **League switcher** (Teams page): short-code chips; each is named in full for screen readers, and
  the selected one is `primary`. Many leagues scroll sideways.

## Player columns

Search results and recent players on Players are one row per player with one column per league
(`features/player-search/PlayerTable.tsx`). A cell says **Add**, the waiver day (**Claim** when the
day isn't known), **Yours** (only with a Viewing-as team), **Taken**, **No slot**, or **Unknown**
with the `unchecked` outline. While loading it is a blank placeholder. Columns are 50px; past three
leagues they scroll sideways together with their headings, and the names stay put.

## Player page

`features/player-search/PlayerPage.tsx`. Below 1024px it is the whole screen under "‹ Players", and
going back keeps the search text and scroll place; from 1024px it is a `raised` card beside the list.

- **Header**: the photo on a wash of the NFL team's colour that ends above the name. With no photo or
  no NFL team it is shorter and plain `card`.
- **In your leagues**: every configured league by full name, its status in the state's colour, one
  button (the add page when addable, your team's page when yours), the drop hint under an addable
  one, and "Try again" with the dashed style when it couldn't be checked. Rows load separately.
- **Across Sleeper**: 4 hours, 24 hours and 7 days from the top 100. Adds and drops are shown apart;
  outside the list reads "Not in the top 100", a failed read "Couldn't load".
- **Waiver ranks**: both panels' ranks, then each one's FAAB, note and page, named.
- **Moves**: the last 4 weeks, one line each; a league that couldn't be read is named.

## Accessibility (practical, not a full audit)

- Every control has a visible focus ring from one global `:focus-visible` rule.
- Every control and control group has an accessible name.
- Status is never colour-only: words, a sign or a position say it too, and a failed
  or missing read says so.
- Text and outlines keep their contrast in both themes. Touch targets follow
  "Touch targets" below.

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
  Make each child at least 44px both ways, as `LeagueSwitcher` does, or give the container
  enough padding on touch.
- Where neighbours sit closer than 44px, add `pointer-coarse:` spacing (e.g.
  `pointer-coarse:py-3` on list rows). Otherwise the later neighbour wins the
  overlap.

`src/styles/touchTargets.test.tsx` pins the rule and checks that each shared
primitive renders an element it reaches. jsdom has no layout, so rendered sizes
are checked in a browser with touch emulation (#162).
