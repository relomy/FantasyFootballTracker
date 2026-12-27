import { readFileSync } from "node:fs";
import { assert, describe, expect, it } from "vitest";
import { NFL_TEAM_COLORS } from "../lib/nflTeamColors";
import { WASH_END, WASH_STRENGTH, WASH_TEXT_START } from "../lib/teamWash";

const css = readFileSync("src/styles/tokens.css", "utf8");

type Tokens = Record<string, string>;

function block(selector: string): Tokens {
  const start = css.indexOf(`${selector} {`);
  const body = css.slice(start, css.indexOf("}", start));
  const out: Tokens = {};
  for (const [, name, value] of body.matchAll(/--([\w-]+):\s*([^;]+);/g)) {
    assert.isDefined(name);
    assert.isDefined(value);
    out[name] = value.trim();
  }
  return out;
}

/** The value of `--name`; fails the test when the palette lacks it. */
function token(tokens: Tokens, name: string): string {
  const value = tokens[name];
  assert.isDefined(value, `--${name} is not defined`);
  return value;
}

type Rgb = [number, number, number];

/** sRGB channels in 0..1 from an "H S% L%" token triplet. */
function rgb(triplet: string): Rgb {
  const [h, s, l] = (triplet.match(/[\d.]+/g) ?? []).map(Number);
  assert(
    h !== undefined && s !== undefined && l !== undefined,
    `not an "H S% L%" triplet: ${triplet}`,
  );
  const sat = s / 100;
  const lig = l / 100;
  const a = sat * Math.min(lig, 1 - lig);
  const channel = (n: number) => {
    const k = (n + h / 30) % 12;
    return lig - a * Math.max(-1, Math.min(k - 3, 9 - k, 1));
  };
  return [channel(0), channel(8), channel(4)];
}

const linear = (v: number) =>
  v <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4;

function luminance(colour: string | Rgb): number {
  const [r, g, b] = typeof colour === "string" ? rgb(colour) : colour;
  return 0.2126 * linear(r) + 0.7152 * linear(g) + 0.0722 * linear(b);
}

function contrast(a: string | Rgb, b: string | Rgb): number {
  const [x, y] = [luminance(a), luminance(b)];
  return (Math.max(x, y) + 0.05) / (Math.min(x, y) + 0.05);
}

/** `top` at `alpha` composited over `base`, as `bg-<token>/15` renders on a card. */
function over(base: string, top: string, alpha: number): Rgb {
  const [br, bg, bb] = rgb(base);
  const [tr, tg, tb] = rgb(top);
  const mix = (b: number, t: number) => b * (1 - alpha) + t * alpha;
  return [mix(br, tr), mix(bg, tg), mix(bb, tb)];
}

const SURFACES = ["background", "raised", "card"];
const on = (fgs: string[], bgs: string[]): [string, string][] =>
  fgs.flatMap((fg) => bgs.map((bg): [string, string] => [fg, bg]));

const PAIRS: [string, string][] = [
  ...on(["heading", "foreground", "muted-foreground"], SURFACES),
  ...on(
    ["cant-play", "add-now", "wait", "being-added", "being-dropped", "yours"],
    SURFACES,
  ),
  ...on(
    ["foreground", "muted-foreground", "wait"],
    ["muted", "secondary", "accent"],
  ),
  ["add-now-cell-foreground", "add-now-cell"],
  ["wait-cell-foreground", "wait-cell"],
  ["yours-cell-foreground", "yours-cell"],
  ["card-foreground", "card"],
  ["popover-foreground", "popover"],
  ["primary-foreground", "primary"],
  ["secondary-foreground", "secondary"],
  ["accent-foreground", "accent"],
];

/** A token as the `#rrggbb` it renders as. */
const hex = (triplet: string) =>
  `#${rgb(triplet)
    .map((v) =>
      Math.round(v * 255)
        .toString(16)
        .padStart(2, "0"),
    )
    .join("")}`;

/* oxlint-disable local/no-raw-colour -- the spec's colour table (#357), pinned here */
// One token per meaning: [token, dark, light].
const MEANINGS: [string, string, string][] = [
  ["cant-play", "#f38ba8", "#b81c47"],
  ["add-now", "#a6e3a1", "#1f6b34"],
  ["add-now-cell", "#36594b", "#c3e8cb"],
  ["add-now-cell-foreground", "#d6f5d3", "#124a24"],
  ["wait", "#f9e2af", "#7a5000"],
  ["wait-cell", "#5a5140", "#f5e0a6"],
  ["wait-cell-foreground", "#fbecc9", "#5a3c00"],
  ["being-added", "#fab387", "#a84308"],
  ["being-dropped", "#74c7ec", "#0b628b"],
  ["yours", "#b4befe", "#4450b5"],
  ["yours-cell", "#414775", "#cdd3fb"],
  ["yours-cell-foreground", "#dfe3ff", "#2b3388"],
  ["background", "#1e1e2e", "#f7f8fc"],
  ["raised", "#181825", "#eceef6"],
  ["card", "#292b3f", "#e9ebf5"],
  ["heading", "#ffffff", "#14162b"],
  ["foreground", "#cdd6f4", "#2e3150"],
  ["muted-foreground", "#b8bfda", "#545a78"],
  // Selected controls use the text colours, not a signal colour.
  ["primary", "#cdd6f4", "#2e3150"],
  ["primary-foreground", "#1e1e2e", "#f7f8fc"],
];
/* oxlint-enable local/no-raw-colour */

describe.each([
  ["light", ":root", 2],
  ["dark", ".dark", 1],
] as const)("%s palette", (_name, selector, column) => {
  const tokens = block(selector);

  it.each(MEANINGS)("--%s is the spec's colour", (...meaning) => {
    expect(hex(token(tokens, meaning[0]))).toBe(meaning[column]);
  });

  it.each(PAIRS)("%s on %s meets WCAG AA (4.5:1)", (fg, bg) => {
    expect(
      contrast(token(tokens, fg), token(tokens, bg)),
    ).toBeGreaterThanOrEqual(4.5);
  });

  // The Can't play pill renders `text-cant-play` on `bg-cant-play/10`.
  it.each(SURFACES)(
    "cant-play text on its 10%% tint over %s meets WCAG AA (4.5:1)",
    (surface) => {
      const text = token(tokens, "cant-play");
      const tint = over(token(tokens, surface), text, 0.1);
      expect(contrast(text, tint)).toBeGreaterThanOrEqual(4.5);
    },
  );

  it.each(SURFACES)(
    "the couldn't-be-checked outline is 3:1 on %s",
    (surface) => {
      expect(
        contrast(token(tokens, "unchecked"), token(tokens, surface)),
      ).toBeGreaterThanOrEqual(3);
    },
  );
});

describe("self-hosted type", () => {
  it.each(["index.html", "src/styles/tailwind.css", "src/styles/tokens.css"])(
    "%s loads no font or stylesheet from another site",
    (file) => {
      expect(readFileSync(file, "utf8")).not.toMatch(
        /(?:href=|@import\s+|url\()\s*["']?(?:https?:)?\/\//,
      );
    },
  );

  it("loads Archivo with its width axis from the app's own bundle", () => {
    expect(readFileSync("src/styles/tailwind.css", "utf8")).toContain(
      "@fontsource-variable/archivo/wdth.css",
    );
    expect(block(":root")["font-sans"]).toContain("Archivo Variable");
  });
});

describe("shared design tokens", () => {
  const root = block(":root");

  it.each([
    "radius",
    "radius-card",
    "space-1",
    "space-2",
    "space-4",
    "space-card",
    "text-xs",
    "text-sm",
    "text-base",
    "text-lg",
    "text-xl",
    "font-sans",
  ])("defines --%s once on :root", (name) => {
    expect(root[name]).toBeTruthy();
  });

  it("dark defines every colour token light does", () => {
    const shared = /^(radius|space-|text-|font-)/;
    expect(Object.keys(block(".dark")).toSorted()).toEqual(
      Object.keys(root)
        .filter((name) => !shared.test(name))
        .toSorted(),
    );
  });

  it("dark palette is designed, not an inversion of light", () => {
    const light = block(":root");
    const dark = block(".dark");
    // A pure inversion would swap background lightness; dark must have its own
    // tinted (non-neutral) surfaces and a brighter accent than light.
    expect(dark.background).not.toBe(light.background);
    expect(luminance(token(dark, "primary"))).toBeGreaterThan(
      luminance(token(light, "primary")),
    );
    expect(token(dark, "background").split(" ")[1]).not.toBe("0%");
  });
});

/** A "#rrggbb" team colour at `alpha` over a surface token. */
function washOver(surface: string, colour: string, alpha: number): Rgb {
  const channel = (i: number) =>
    parseInt(colour.slice(1 + i * 2, 3 + i * 2), 16) / 255;
  const [r, g, b] = rgb(surface);
  const mix = (under: number, i: number) =>
    under * (1 - alpha) + channel(i) * alpha;
  return [mix(r, 0), mix(g, 1), mix(b, 2)];
}

// The team wash behind a player's card: its strength where the text starts, at most.
describe.each([":root", ".dark"])("team wash (%s)", (selector) => {
  const tokens = block(selector);
  const alpha = WASH_STRENGTH * (1 - WASH_TEXT_START / WASH_END);

  it.each(Object.entries(NFL_TEAM_COLORS))(
    "keeps a card's text at 4.5:1 over %s",
    (_, colour) => {
      const wash = washOver(token(tokens, "card"), colour, alpha);
      for (const name of [
        "heading",
        "muted-foreground",
        "cant-play",
        "wait",
        "being-dropped",
      ]) {
        expect(
          contrast(token(tokens, name), wash),
          name,
        ).toBeGreaterThanOrEqual(4.5);
      }
    },
  );
});

// The player page's header washes the NFL team's colour over the page (48% at its strongest, a
// desktop card sits on --raised). The way back is written on it.
describe.each([":root", ".dark"])("player header wash (%s)", (selector) => {
  const tokens = block(selector);

  it.each(Object.entries(NFL_TEAM_COLORS))(
    "keeps the heading at 4.5:1 over %s",
    (_, colour) => {
      for (const surface of ["background", "raised"]) {
        const wash = washOver(token(tokens, surface), colour, 0.48);
        expect(
          contrast(token(tokens, "heading"), wash),
          surface,
        ).toBeGreaterThanOrEqual(4.5);
      }
    },
  );
});
