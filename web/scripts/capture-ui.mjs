#!/usr/bin/env node
// Captures UI screenshots (desktop 1440x900, mobile 390x844) for visual checks and before/after comparison.
// Usage: npm run capture:ui   (from web/)
// Env: BASE_URL (default http://localhost:5173), OUT_DIR (default web/ui-captures/<date>, gitignored).
// Prereqs: API on :5231 with real data, `npm run dev` running, and `npx playwright install chromium` once.
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { chromium } from "playwright";

const BASE = process.env.BASE_URL ?? "http://localhost:5173";
const OUT =
  process.env.OUT_DIR ??
  path.join(
    path.dirname(fileURLToPath(import.meta.url)),
    "..",
    "ui-captures",
    new Date().toISOString().slice(0, 10),
  );
fs.mkdirSync(OUT, { recursive: true });

const VIEWPORTS = {
  desktop: { width: 1440, height: 900 },
  mobile: { width: 390, height: 844 },
};
const LEAGUES = [
  ["sleeper", "1182720917335293952", "sleeper-shadynasty"],
  ["sleeper", "1222971318589194240", "sleeper-longest-yard"],
  ["espn", "427822", "espn-gentlemen"],
];

const browser = await chromium.launch();
const log = [];

async function newPage(vp, theme) {
  const ctx = await browser.newContext({
    viewport: VIEWPORTS[vp],
    colorScheme: theme,
    deviceScaleFactor: 1,
  });
  await ctx.addInitScript((t) => localStorage.setItem("fft-theme", t), theme);
  return { ctx, page: await ctx.newPage() };
}
async function settle(page) {
  await page.waitForLoadState("networkidle").catch(() => {});
  await page.waitForTimeout(600);
}
async function shot(page, vp, name, theme = "light") {
  const file = `${vp}-${name}${theme === "dark" ? "-dark" : ""}.png`;
  await page.screenshot({ path: path.join(OUT, file), fullPage: true });
  log.push(file);
}
async function step(label, fn) {
  try {
    await fn();
  } catch (e) {
    console.warn(`SKIP ${label}: ${e.message.split("\n")[0]}`);
  }
}

for (const vp of Object.keys(VIEWPORTS)) {
  for (const theme of ["light", "dark"]) {
    const { ctx, page } = await newPage(vp, theme);
    const full = theme === "light"; // extra states only in light to limit volume

    // Home redirect + each league
    for (const [prov, id, slug] of LEAGUES) {
      if (!full && slug !== "sleeper-shadynasty") continue;
      await step(`league ${slug}`, async () => {
        await page.goto(`${BASE}/league/${prov}/${id}`);
        await settle(page);
        await shot(page, vp, `league-${slug}`, theme);
      });
    }
    await step("home", async () => {
      await page.goto(`${BASE}/`);
      await settle(page);
      await shot(page, vp, "home-redirect", theme);
    });

    // Trending
    await step("trending", async () => {
      await page.goto(`${BASE}/trending`);
      await settle(page);
      await shot(page, vp, "trending", theme);
    });

    // Player
    await step("player", async () => {
      await page.goto(`${BASE}/player`);
      await settle(page);
      await shot(page, vp, "player-empty", theme);
    });

    if (full) {
      await step("league picker open", async () => {
        await page.goto(`${BASE}/league/sleeper/${LEAGUES[0][1]}`);
        await settle(page);
        await page.locator("#league-picker").click();
        await page.waitForTimeout(400);
        await shot(page, vp, "league-picker-open");
        await page.keyboard.press("Escape");
      });
      await step("trending lookback open", async () => {
        await page.goto(`${BASE}/trending`);
        await settle(page);
        await page.locator("#position").click();
        await page.waitForTimeout(400);
        await shot(page, vp, "trending-position-open");
        await page.keyboard.press("Escape");
      });
      await step("trending filtered", async () => {
        await page.getByLabel("Find a player").fill("zzzzqq");
        await page.waitForTimeout(500);
        await shot(page, vp, "trending-filter-no-match");
      });
      await step("player search results", async () => {
        await page.goto(`${BASE}/player`);
        await settle(page);
        await page.getByPlaceholder("Search player by name…").fill("mahomes");
        await page.waitForTimeout(1200);
        await shot(page, vp, "player-search-results");
        await page.keyboard.press("ArrowDown");
        await page.keyboard.press("Enter");
        await settle(page);
        await shot(page, vp, "player-detail");
      });
      await step("player no results", async () => {
        await page.goto(`${BASE}/player`);
        await settle(page);
        await page.getByPlaceholder("Search player by name…").fill("zzzzqqxx");
        await page.waitForTimeout(1200);
        await shot(page, vp, "player-search-no-results");
      });
    }
    await ctx.close();
  }

  // Error state: API unreachable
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
    ["/trending", "trending"],
  ]) {
    await step(`error ${name}`, async () => {
      await page.goto(`${BASE}${route}`);
      await settle(page);
      await shot(page, vp, `error-api-500-${name}`);
    });
  }
  await ctx.close();
}

await browser.close();
console.log(`Saved ${log.length} screenshots to ${OUT}`);
console.log(log.join("\n"));
