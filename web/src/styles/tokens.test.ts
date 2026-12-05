import { readFileSync } from "node:fs";
import { describe, expect, it } from "vitest";

const css = readFileSync("src/styles/tokens.css", "utf8");

function block(selector: string): Record<string, string> {
  const start = css.indexOf(`${selector} {`);
  const body = css.slice(start, css.indexOf("}", start));
  const out: Record<string, string> = {};
  for (const m of body.matchAll(/--([\w-]+):\s*([^;]+);/g))
    out[m[1]] = m[2].trim();
  return out;
}

function luminance(triplet: string): number {
  const [h, s, l] = triplet.match(/[\d.]+/g)!.map(Number);
  const sat = s / 100;
  const lig = l / 100;
  const a = sat * Math.min(lig, 1 - lig);
  const channel = (n: number) => {
    const k = (n + h / 30) % 12;
    const v = lig - a * Math.max(-1, Math.min(k - 3, 9 - k, 1));
    return v <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4;
  };
  return 0.2126 * channel(0) + 0.7152 * channel(8) + 0.0722 * channel(4);
}

function contrast(a: string, b: string): number {
  const [hi, lo] = [luminance(a), luminance(b)].sort((x, y) => y - x);
  return (hi + 0.05) / (lo + 0.05);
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
    expect(contrast(tokens[fg], tokens[bg])).toBeGreaterThanOrEqual(4.5);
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

  it("dark palette is designed, not an inversion of light", () => {
    const light = block(":root");
    const dark = block(".dark");
    // A pure inversion would swap background lightness; dark must have its own
    // tinted (non-neutral) surfaces and a brighter accent than light.
    expect(dark.background).not.toBe(light.background);
    expect(luminance(dark.primary)).toBeGreaterThan(luminance(light.primary));
    expect(dark.background.split(" ")[1]).not.toBe("0%");
  });
});
