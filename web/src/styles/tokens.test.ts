import { readFileSync } from "node:fs";
import { assert, describe, expect, it } from "vitest";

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

const PAIRS: [string, string][] = [
  ["foreground", "background"],
  ["card-foreground", "card"],
  ["popover-foreground", "popover"],
  ["muted-foreground", "background"],
  ["muted-foreground", "card"],
  ["muted-foreground", "muted"],
  ["primary-foreground", "primary"],
  ["secondary-foreground", "secondary"],
  ["primary", "background"],
  ["positive", "card"],
  ["negative", "card"],
  ["attention", "card"],
  ["serious", "card"],
  ["destructive-foreground", "destructive"],
];

describe.each([
  ["light", ":root"],
  ["dark", ".dark"],
])("%s palette", (_name, selector) => {
  const tokens = block(selector);

  it.each(PAIRS)("%s on %s meets WCAG AA (4.5:1)", (fg, bg) => {
    expect(
      contrast(token(tokens, fg), token(tokens, bg)),
    ).toBeGreaterThanOrEqual(4.5);
  });

  // Tinted pills (InjuryBadge, StatusPill) render `text-<tone>` on `bg-<tone>/15` over a card.
  it.each(["attention", "serious"])(
    "%s text on its 15%% tint over card meets WCAG AA (4.5:1)",
    (tone) => {
      const text = token(tokens, tone);
      const tint = over(token(tokens, "card"), text, 0.15);
      expect(contrast(text, tint)).toBeGreaterThanOrEqual(4.5);
    },
  );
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
