// The browser checks' one shared core: viewports, mock-server ports, the theme storage key, and
// the page setup that e2e/support.ts (the specs), scripts/capture-ui.mjs and scripts/pr-screens.mjs
// all need. The scripts import it as TypeScript through Node's type stripping, so imports here
// keep their `.ts` extension and types are `import type`.
import {
  expect,
  type BrowserContextOptions,
  type Page,
} from "@playwright/test";
import { THEME_STORAGE_KEY } from "../src/lib/theme.ts";
import { MOCK_NOW } from "../src/mock/fixtures/players.ts";

export type Theme = "light" | "dark";

export const VIEWPORTS = {
  phone: { width: 390, height: 844 },
  desktop: { width: 1440, height: 900 },
} as const;

/** One port per user of the mock-data dev server, so none reuses another's. Not Vite's 5173. */
export const MOCK_PORTS = { e2e: 5174, capture: 5175, screens: 5176 } as const;

// The waiver tag's weekday depends on both.
export const LOCALE = "en-US";
export const TIMEZONE = "UTC";

export { THEME_STORAGE_KEY };

/** Context options for a script that makes its own browser context. */
export function contextOptions(
  viewport: { width: number; height: number },
  theme: Theme,
): BrowserContextOptions {
  return {
    viewport,
    locale: LOCALE,
    timezoneId: TIMEZONE,
    colorScheme: theme,
    deviceScaleFactor: 1,
  };
}

export type PrepareOptions = {
  theme: Theme;
  /** Start the clock at the mock fixtures' instant (and let it run, so debounces still fire). */
  pinClock: boolean;
  /** Do not count /api answers of 400 or more as problems. */
  allowApiErrors: boolean;
};

/**
 * Sets the page's theme before first paint, optionally pins the clock, and starts collecting
 * problems: an uncaught page error, or an /api answer of 400 or more (a missing fixture
 * answers 404). The returned array fills as they happen.
 */
export async function preparePage(
  page: Page,
  { theme, pinClock, allowApiErrors }: PrepareOptions,
): Promise<string[]> {
  const problems: string[] = [];
  page.on("pageerror", (e) => problems.push(`page error: ${e.message}`));
  page.on("response", (r) => {
    if (!allowApiErrors && r.url().includes("/api/") && r.status() >= 400)
      problems.push(`${r.status()} from ${r.url()}`);
  });
  if (pinClock) await page.clock.install({ time: new Date(MOCK_NOW) });
  await page.addInitScript(
    ({ key, value }) => localStorage.setItem(key, value),
    {
      key: THEME_STORAGE_KEY,
      value: theme,
    },
  );
  return problems;
}

/** Waits for the page's requests to finish and its loading states to clear. */
export async function settle(page: Page): Promise<void> {
  await page.waitForLoadState("networkidle");
  await expect(page.getByText(/^(Loading|Searching)/)).toHaveCount(0);
}
