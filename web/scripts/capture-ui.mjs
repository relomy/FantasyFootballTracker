#!/usr/bin/env node
// Captures UI screenshots (desktop and phone viewports, see e2e/browser.ts) for visual checks and before/after comparison.
// Usage: npm run capture:ui [-- --mock]   (from web/)
// A failed step prints FAIL, the run finishes the remaining steps, then exits 1: a missing control
// or page is a failure, never a skipped shot.
// Env: BASE_URL (default http://localhost:5173), OUT_DIR (default web/ui-captures/<date>, gitignored).
// Leagues and the searched player come from the API at BASE_URL, so any data set works.
// Real data: API on :5231 and `npm run dev` running. `--mock`: starts a mock-data dev server itself
// (BASE_URL ignored), so no API or credentials are needed.
// Once per machine: `npx playwright install chromium`.
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { chromium } from "playwright";
import {
  MOCK_PORTS,
  VIEWPORTS,
  contextOptions,
  preparePage,
  settle,
} from "../e2e/browser.ts";
import { startMockServer } from "./mock-server.mjs";

const webDir = path.join(path.dirname(fileURLToPath(import.meta.url)), "..");
const useMock = process.argv.includes("--mock");
const mockServer = useMock ? await startMockServer(MOCK_PORTS.capture) : null;
const BASE =
  mockServer?.base ?? process.env.BASE_URL ?? "http://localhost:5173";
const OUT =
  process.env.OUT_DIR ??
  path.join(webDir, "ui-captures", new Date().toISOString().slice(0, 10));
fs.mkdirSync(OUT, { recursive: true });

const searchbox = (page) =>
  page.getByRole("searchbox", { name: "Search players" });

async function getApiJson(route) {
  const res = await fetch(`${BASE}${route}`);
  if (!res.ok) throw new Error(`GET ${route} answered ${res.status}`);
  return res.json();
}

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

  async function newPage(vp, theme, { allowApiErrors = false } = {}) {
    const ctx = await browser.newContext(contextOptions(VIEWPORTS[vp], theme));
    const page = await ctx.newPage();
    // Mock data is ours, so a page error or failed /api call there is a defect; real data may
    // answer 4xx legitimately, so only the mock run enforces it.
    const problems = await preparePage(page, {
      theme,
      pinClock: useMock,
      allowApiErrors: allowApiErrors || !useMock,
    });
    return { ctx, page, problems };
  }
  async function shot(page, vp, name, theme = "light") {
    const file = `${vp}-${name}${theme === "dark" ? "-dark" : ""}.png`;
    await page.screenshot({ path: path.join(OUT, file), fullPage: true });
    log.push(file);
  }
  let where = ""; // viewport and theme of the steps running now, named in a failure
  let problems = []; // the current page's, from preparePage
  async function step(label, fn) {
    problems.length = 0;
    try {
      await fn();
      if (useMock && problems.length > 0) throw new Error(problems.join("; "));
    } catch (e) {
      const reason = e instanceof Error ? e.message : String(e);
      failures.push(`${where} ${label}`);
      console.error(`FAIL ${where} ${label}: ${reason.split("\n")[0]}`);
    }
  }

  for (const vp of Object.keys(VIEWPORTS)) {
    for (const theme of ["light", "dark"]) {
      where = `${vp}/${theme}`;
      const made = await newPage(vp, theme);
      const { ctx, page } = made;
      problems = made.problems;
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
          await page.getByRole("button", { name: "Rising" }).click();
          await settle(page);
          await page.getByRole("combobox", { name: "Position" }).click();
          await page.getByRole("option", { name: "All positions" }).waitFor();
          await shot(page, vp, "market-position-open");
          await page.keyboard.press("Escape");
        });
        await step("market filtered", async () => {
          await page.getByLabel("Find a player").fill("zzzzqq");
          await page.getByText("Nothing worth a look right now.").waitFor();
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
          await page.getByText(/No player matches/).waitFor();
          await shot(page, vp, "player-search-no-results");
        });
      }
      await ctx.close();
    }

    // Error state: API unreachable
    where = `${vp}/light`;
    const made = await newPage(vp, "light", { allowApiErrors: true });
    const { ctx, page } = made;
    problems = made.problems;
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
  mockServer?.stop();
}

console.log(`Saved ${log.length} screenshots to ${OUT}`);
console.log(log.join("\n"));
if (failures.length > 0) {
  console.error(`\n${failures.length} step(s) failed: ${failures.join(", ")}`);
  process.exitCode = 1;
}
