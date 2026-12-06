#!/usr/bin/env node
// Captures UI screenshots (desktop 1440x900, mobile 390x844) for visual checks and before/after comparison.
// Usage: npm run capture:ui [-- --mock]   (from web/)
// A failed step prints FAIL, the run finishes the remaining steps, then exits 1: a missing control
// or page is a failure, never a skipped shot.
// Env: BASE_URL (default http://localhost:5173), OUT_DIR (default web/ui-captures/<date>, gitignored).
// Leagues and the searched player come from the API at BASE_URL, so any data set works.
// Real data: API on :5231 and `npm run dev` running. `--mock`: starts a mock-data dev server itself
// (port 5175, BASE_URL ignored), so no API or credentials are needed.
// Once per machine: `npx playwright install chromium`.
import { spawn } from "node:child_process";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { chromium } from "playwright";

const webDir = path.join(path.dirname(fileURLToPath(import.meta.url)), "..");
const useMock = process.argv.includes("--mock");
const MOCK_PORT = 5175;
const BASE = useMock
  ? `http://localhost:${MOCK_PORT}`
  : (process.env.BASE_URL ?? "http://localhost:5173");
const OUT =
  process.env.OUT_DIR ??
  path.join(webDir, "ui-captures", new Date().toISOString().slice(0, 10));
fs.mkdirSync(OUT, { recursive: true });

const VIEWPORTS = {
  desktop: { width: 1440, height: 900 },
  mobile: { width: 390, height: 844 },
};

/** Starts `vite --mode mock` on MOCK_PORT and resolves once it answers. */
async function startMockServer() {
  const viteBin = path.join(webDir, "node_modules", "vite", "bin", "vite.js");
  const server = spawn(
    process.execPath,
    [viteBin, "--mode", "mock", "--port", String(MOCK_PORT), "--strictPort"],
    { cwd: webDir, stdio: "inherit" },
  );
  let exited = false;
  server.on("exit", () => {
    exited = true;
  });
  for (let i = 0; i < 100; i += 1) {
    if (exited) throw new Error("the mock dev server exited before it was up");
    const up = await fetch(BASE).then(
      (r) => r.ok,
      () => false,
    );
    if (up) return server;
    await new Promise((resolve) => setTimeout(resolve, 300));
  }
  server.kill();
  throw new Error(`the mock dev server did not answer at ${BASE}`);
}

async function settle(page) {
  await page.waitForLoadState("networkidle");
  await page.waitForTimeout(600);
}

const searchbox = (page) =>
  page.getByRole("searchbox", { name: "Search players" });

async function getApiJson(route) {
  const res = await fetch(`${BASE}${route}`);
  if (!res.ok) throw new Error(`GET ${route} answered ${res.status}`);
  return res.json();
}

const mockServer = useMock ? await startMockServer() : null;
const failures = [];
const log = [];
let browser;

try {
  const leagues = await getApiJson("/api/leagues");
  if (leagues.length === 0) throw new Error("/api/leagues returned no leagues");
  const trending = await getApiJson("/api/trending/players?lookbackHours=24");
  const firstAdd = trending.adds.items[0]?.player.fullName;
  if (!firstAdd) throw new Error("trending has no add to search for");
  const searchTerm = firstAdd.split(" ").at(-1);

  browser = await chromium.launch();

  async function newPage(vp, theme) {
    const ctx = await browser.newContext({
      viewport: VIEWPORTS[vp],
      colorScheme: theme,
      deviceScaleFactor: 1,
    });
    await ctx.addInitScript((t) => localStorage.setItem("fft-theme", t), theme);
    return { ctx, page: await ctx.newPage() };
  }
  async function shot(page, vp, name, theme = "light") {
    const file = `${vp}-${name}${theme === "dark" ? "-dark" : ""}.png`;
    await page.screenshot({ path: path.join(OUT, file), fullPage: true });
    log.push(file);
  }
  let where = ""; // viewport and theme of the steps running now, named in a failure
  async function step(label, fn) {
    try {
      await fn();
    } catch (e) {
      const reason = e instanceof Error ? e.message : String(e);
      failures.push(`${where} ${label}`);
      console.error(`FAIL ${where} ${label}: ${reason.split("\n")[0]}`);
    }
  }

  for (const vp of Object.keys(VIEWPORTS)) {
    for (const theme of ["light", "dark"]) {
      where = `${vp}/${theme}`;
      const { ctx, page } = await newPage(vp, theme);
      const full = theme === "light"; // extra states only in light to limit volume

      // Each configured league (dark: the first only).
      for (const [i, l] of leagues.entries()) {
        if (!full && i > 0) continue;
        await step(`league ${l.provider}/${l.leagueId}`, async () => {
          await page.goto(`${BASE}/league/${l.provider}/${l.leagueId}`);
          await settle(page);
          await shot(page, vp, `league-${i + 1}-${l.provider}`, theme);
        });
      }
      await step("home", async () => {
        await page.goto(`${BASE}/`);
        await settle(page);
        await shot(page, vp, "home-redirect", theme);
      });
      await step("market", async () => {
        await page.goto(`${BASE}/trending`);
        await settle(page);
        await shot(page, vp, "market", theme);
      });
      await step("players", async () => {
        await page.goto(`${BASE}/player`);
        await settle(page);
        await shot(page, vp, "players-empty", theme);
      });

      if (full) {
        await step("market position open", async () => {
          await page.goto(`${BASE}/trending`);
          await settle(page);
          await page.getByRole("combobox", { name: "Position" }).click();
          await page.getByRole("option", { name: "All positions" }).waitFor();
          await shot(page, vp, "market-position-open");
          await page.keyboard.press("Escape");
        });
        await step("market filtered", async () => {
          await page.getByLabel("Find a player").fill("zzzzqq");
          await page.waitForTimeout(500);
          await shot(page, vp, "market-filter-no-match");
        });
        await step("player search results and detail", async () => {
          await page.goto(`${BASE}/player`);
          await settle(page);
          await searchbox(page).fill(searchTerm);
          const results = page.getByRole("list", { name: "Search results" });
          await results.waitFor();
          await settle(page);
          await shot(page, vp, "player-search-results");
          await results.getByRole("link").first().click();
          await page.getByRole("heading", { level: 2 }).first().waitFor();
          await settle(page);
          await shot(page, vp, "player-detail");
        });
        await step("player no results", async () => {
          await page.goto(`${BASE}/player`);
          await settle(page);
          await searchbox(page).fill("zzzzqqxx");
          await page.getByText(/No players match/).waitFor();
          await shot(page, vp, "player-search-no-results");
        });
      }
      await ctx.close();
    }

    // Error state: API unreachable
    where = `${vp}/light`;
    const { ctx, page } = await newPage(vp, "light");
    await page.route("**/api/**", (r) =>
      r.fulfill({
        status: 500,
        contentType: "application/json",
        body: '{"title":"Simulated failure","status":500}',
      }),
    );
    for (const [route, name] of [
      ["/league", "league"],
      ["/trending", "market"],
    ]) {
      await step(`error ${name}`, async () => {
        await page.goto(`${BASE}${route}`);
        await settle(page);
        await shot(page, vp, `error-api-500-${name}`);
      });
    }
    await ctx.close();
  }
} catch (e) {
  // Setup failed (no API, no leagues, no browser): nothing was captured to trust.
  failures.push("setup");
  console.error(`FAIL setup: ${e instanceof Error ? e.message : String(e)}`);
} finally {
  await browser?.close();
  mockServer?.kill();
}

console.log(`Saved ${log.length} screenshots to ${OUT}`);
console.log(log.join("\n"));
if (failures.length > 0) {
  console.error(`\n${failures.length} step(s) failed: ${failures.join(", ")}`);
  process.exitCode = 1;
}
