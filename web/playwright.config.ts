// Browser checks (`npm run e2e`): the specs in e2e/ against the UI in mock-data mode, at a
// 390px phone and a 1440px desktop viewport, each in light and dark. Run before merging a UI
// PR; see docs/TESTING.md "Browser checks".
import { defineConfig } from "@playwright/test";
import { LOCALE, MOCK_PORTS, TIMEZONE, VIEWPORTS } from "./e2e/browser.ts";
import type { ThemeOptions } from "./e2e/support.ts";

const PORT = MOCK_PORTS.e2e;
const { phone, desktop } = VIEWPORTS;

export default defineConfig<ThemeOptions>({
  testDir: "e2e",
  fullyParallel: true,
  forbidOnly: true,
  retries: 0,
  reporter: "list",
  use: {
    baseURL: `http://localhost:${PORT}`,
    locale: LOCALE,
    timezoneId: TIMEZONE,
    trace: "retain-on-failure",
  },
  projects: [
    { name: "phone-light", use: { viewport: phone, theme: "light" } },
    { name: "phone-dark", use: { viewport: phone, theme: "dark" } },
    { name: "desktop-light", use: { viewport: desktop, theme: "light" } },
    { name: "desktop-dark", use: { viewport: desktop, theme: "dark" } },
  ],
  webServer: {
    command: `npx vite --mode mock --port ${PORT} --strictPort`,
    url: `http://localhost:${PORT}`,
    reuseExistingServer: false,
    timeout: 60_000,
  },
});
