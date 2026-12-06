#!/usr/bin/env node
// Screenshots for a UI PR: captures the standard pages in mock-data mode, publishes them to the
// `pr-screenshots` branch under pr-<number>/ (through a temporary worktree; the current checkout
// never switches) and prints the "## Screenshots" Markdown for the PR body.
// Usage: npm run pr:screens -- <pr-number> [/extra/route ...] [--edit] [--dry-run]   (from web/)
//   --edit     also put the section into the PR body with `gh pr edit` (replacing any earlier one)
//   --dry-run  capture only: print the files and the Markdown, push nothing
// Standard set: My team, Market, Players (a search), Player detail; 390px phone and 1440px
// desktop; light and dark. Extra routes get the same four views. Synthetic mock data only.
// Needs `npx playwright install chromium` once, and `gh` for --edit. Never force-pushes.
import { execFileSync } from "node:child_process";
import { mkdtempSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { chromium } from "playwright";
import { MOCK_NOW } from "../src/mock/fixtures/players.ts";
import { startMockServer } from "./mock-server.mjs";
import {
  parseArgs,
  publishScreenshots,
  repoSlug,
  screenshotsMarkdown,
  withScreenshots,
} from "./pr-screens-lib.mjs";

const PORT = 5176;
const webDir = path.join(path.dirname(fileURLToPath(import.meta.url)), "..");
const repoRoot = path.join(webDir, "..");

const VIEWPORTS = [
  { name: "phone", size: { width: 390, height: 844 } },
  { name: "desktop", size: { width: 1440, height: 900 } },
];
const THEMES = ["light", "dark"];

// Mock fixture ids: Maple Street Dynasty (owned-by-me team preselected), and Jalen Brooks, who
// is injured and on waivers in one league.
const STANDARD_PAGES = [
  { name: "my-team", group: "My team", route: "/league/sleeper/mock-sl-1" },
  { name: "market", group: "Market", route: "/trending" },
  { name: "players", group: "Players", route: "/player?q=brooks" },
  {
    name: "player-detail",
    group: "Player detail",
    route: "/player?playerId=m-301",
  },
];

const slug = (route) =>
  route
    .replace(/^\//, "")
    .replace(/[^a-z0-9]+/gi, "-")
    .replace(/-+$/, "")
    .toLowerCase();

/** Every page x viewport x theme to capture, with its file name and caption. */
function jobsFor(routes) {
  const pages = [
    ...STANDARD_PAGES,
    ...routes.map((route) => ({
      name: `extra-${slug(route)}`,
      group: `Route ${route}`,
      route,
    })),
  ];
  return pages.flatMap((p) =>
    VIEWPORTS.flatMap((vp) =>
      THEMES.map((theme) => ({
        name: p.name,
        group: p.group,
        route: p.route,
        size: vp.size,
        theme,
        file: `${p.name}-${vp.name}-${theme}.png`,
        caption: `${p.group}, ${vp.name}, ${theme}`,
      })),
    ),
  );
}

async function capture(browser, base, job, outDir) {
  const ctx = await browser.newContext({
    viewport: job.size,
    locale: "en-US",
    timezoneId: "UTC",
    colorScheme: job.theme,
    deviceScaleFactor: 1,
  });
  try {
    await ctx.addInitScript(
      (t) => localStorage.setItem("fft-theme", t),
      job.theme,
    );
    const page = await ctx.newPage();
    // The fixtures' instant, running: "W · Thu" reads the same on every run.
    await page.clock.install({ time: new Date(MOCK_NOW) });
    const failed = [];
    page.on("pageerror", (e) => failed.push(e.message));
    page.on("response", (r) => {
      if (r.url().includes("/api/") && r.status() >= 400)
        failed.push(`${r.status()} from ${r.url()}`);
    });
    await page.goto(`${base}${job.route}`);
    await page.waitForLoadState("networkidle");
    await page.waitForTimeout(800);
    if (failed.length > 0) throw new Error(`${job.file}: ${failed.join("; ")}`);
    await page.screenshot({
      path: path.join(outDir, job.file),
      fullPage: true,
    });
  } finally {
    await ctx.close();
  }
}

async function captureAll(routes) {
  const outDir = mkdtempSync(path.join(tmpdir(), "pr-screens-out-"));
  const server = await startMockServer(PORT);
  const browser = await chromium.launch();
  try {
    const jobs = jobsFor(routes);
    await Promise.all(
      jobs.map((job) => capture(browser, server.base, job, outDir)),
    );
    return { outDir, jobs };
  } finally {
    await browser.close();
    server.stop();
  }
}

const gh = (args) =>
  execFileSync("gh", args, { cwd: repoRoot, encoding: "utf8" });

function editBody(prNumber, block) {
  const body = gh([
    "pr",
    "view",
    String(prNumber),
    "--json",
    "body",
    "--jq",
    ".body",
  ]);
  const file = path.join(
    mkdtempSync(path.join(tmpdir(), "pr-body-")),
    "body.md",
  );
  writeFileSync(file, withScreenshots(body.replace(/\n$/, ""), block));
  gh(["pr", "edit", String(prNumber), "--body-file", file]);
}

async function main() {
  const { prNumber, routes, edit, dryRun } = parseArgs(process.argv.slice(2));
  const { outDir, jobs } = await captureAll(routes);
  console.error(`Captured ${jobs.length} screenshots in ${outDir}`);
  const origin = execFileSync("git", ["remote", "get-url", "origin"], {
    cwd: repoRoot,
    encoding: "utf8",
  });
  const block = screenshotsMarkdown({
    slug: repoSlug(origin),
    prNumber,
    shots: jobs,
  });
  if (!dryRun) {
    const { changed } = publishScreenshots({
      repoRoot,
      prNumber,
      files: jobs.map((j) => ({
        name: j.file,
        path: path.join(outDir, j.file),
      })),
    });
    console.error(
      changed
        ? `Pushed pr-${prNumber}/ to the pr-screenshots branch`
        : `pr-${prNumber}/ on pr-screenshots already matches; nothing pushed`,
    );
    if (edit) {
      editBody(prNumber, block);
      console.error(`Updated the Screenshots section of PR #${prNumber}`);
    }
  } else if (edit) {
    throw new Error(
      "--edit and --dry-run together would link images that were not pushed",
    );
  }
  console.log(block);
}

await main();
