// Browser checks (`npm run e2e`): the specs in e2e/ against the UI in mock-data mode, at a
// 390px phone and a 1440px desktop viewport, each in light and dark. Run before merging a UI
// PR; see docs/TESTING.md "Browser checks".
import { defineConfig } from "@playwright/test";
import type { ThemeOptions } from "./e2e/support";

// Not Vite's 5173, so a dev server already running against the real API is never reused.
const PORT = 5174;

const phone = { width: 390, height: 844 };
const desktop = { width: 1440, height: 900 };

export default defineConfig<ThemeOptions>({
  testDir: "e2e",
  fullyParallel: true,
  forbidOnly: true,
  retries: 0,
  reporter: "list",
  use: {
    baseURL: `http://localhost:${PORT}`,
    // The waiver tag's weekday depends on both.
    locale: "en-US",
    timezoneId: "UTC",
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
