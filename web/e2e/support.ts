// Shared setup for the browser checks: every page runs in the project's theme with the clock
// pinned to the fixtures' instant, and fails the test on an uncaught page error or an /api
// response of 400 or more (a missing fixture answers 404).
import {
  test as base,
  expect,
  type Locator,
  type Page,
} from "@playwright/test";
import { MOCK_NOW } from "../src/mock/fixtures/players";

export type Theme = "light" | "dark";
export type ThemeOptions = { theme: Theme; allowApiErrors: boolean };

export const test = base.extend<ThemeOptions>({
  theme: ["light", { option: true }],
  allowApiErrors: [false, { option: true }],
  page: async ({ page, theme, allowApiErrors }, provide) => {
    const problems: string[] = [];
    page.on("pageerror", (e) => problems.push(`page error: ${e.message}`));
    page.on("response", (r) => {
      if (!allowApiErrors && r.url().includes("/api/") && r.status() >= 400)
        problems.push(`${r.status()} from ${r.url()}`);
    });
    // Starts the clock at the fixtures' instant and lets it run, so debounces still fire.
    await page.clock.install({ time: new Date(MOCK_NOW) });
    await page.addInitScript(
      (t) => localStorage.setItem("fft-theme", t),
      theme,
    );
    await provide(page);
    expect(problems, "page errors and failed /api calls").toEqual([]);
  },
});

export { expect };

/** The page is no wider than the viewport: nothing scrolls sideways. */
export async function expectNoHorizontalOverflow(page: Page): Promise<void> {
  const { scrollWidth, innerWidth } = await page.evaluate(() => ({
    scrollWidth: document.documentElement.scrollWidth,
    innerWidth: window.innerWidth,
  }));
  expect(
    scrollWidth,
    `page overflows a ${innerWidth}px viewport by ${scrollWidth - innerWidth}px`,
  ).toBeLessThanOrEqual(innerWidth);
}

/** Relative luminance (0 black to 1 white) of a computed `rgb(...)` colour. */
function luminance(colour: string): number {
  const channels =
    colour
      .match(/[\d.]+/g)
      ?.slice(0, 3)
      .map(Number) ?? [];
  if (channels.length !== 3) throw new Error(`Unreadable colour: ${colour}`);
  const [r = 0, g = 0, b = 0] = channels.map((c) => {
    const s = c / 255;
    return s <= 0.04045 ? s / 12.92 : ((s + 0.055) / 1.055) ** 2.4;
  });
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

/** The theme is applied to the root and the app surface is actually light or dark. */
export async function expectTheme(page: Page, theme: Theme): Promise<void> {
  await expect(page.locator("html")).toHaveAttribute("data-theme", theme);
  const surface = await page
    .locator("main")
    .locator("xpath=..")
    .evaluate((el) => getComputedStyle(el).backgroundColor);
  const lum = luminance(surface);
  if (theme === "dark")
    expect(lum, `dark surface ${surface}`).toBeLessThan(0.1);
  else expect(lum, `light surface ${surface}`).toBeGreaterThan(0.8);
}

/** Overflow and theme, checked once a page's content has rendered. */
export async function expectLayout(page: Page, theme: Theme): Promise<void> {
  await expectTheme(page, theme);
  await expectNoHorizontalOverflow(page);
}

/** An injury badge: the visible code, with the full status as its title. */
export async function expectInjuryBadge(
  scope: Locator,
  status: string,
  code: string,
): Promise<void> {
  const badge = scope.getByTitle(status, { exact: true });
  await expect(badge).toBeVisible();
  await expect(badge.locator('[aria-hidden="true"]')).toHaveText(code);
}

/** A waiver tag: the visible "W · {day}", with the full clear time as its title. */
export async function expectWaiverTag(
  scope: Locator,
  short: string,
): Promise<void> {
  const tag = scope.getByTitle(/^On waivers until /);
  await expect(tag).toBeVisible();
  await expect(tag.locator('[aria-hidden="true"]')).toHaveText(short);
}

/** True for the phone projects, where the layout stacks and some controls differ. */
export const isPhone = (page: Page): boolean =>
  (page.viewportSize()?.width ?? 0) < 768;
