#!/usr/bin/env node
// Screenshots for a UI PR: captures the standard pages in mock-data mode, publishes them to the
// `pr-screenshots` branch under pr-<number>/ (through a temporary worktree; the current checkout
// never switches) and prints the "## Screenshots" Markdown for the PR body.
// Usage: npm run pr:screens -- <pr-number> [/extra/route ...] [--edit] [--dry-run]   (from web/)
//   --edit     also put the section into the PR body with `gh pr edit` (replacing any earlier one)
//   --dry-run  capture only: print the files and the Markdown, push nothing
// Standard set: Home, Teams, Market (Waiver ranks, Rising, Falling), Players (a search), Player
// detail; 390px phone and 1440px desktop; light and dark. Extra routes get the same four views (ready once the network is idle
// and no loading state shows). Synthetic mock data only; pages come from the mock fixtures.
// Needs `npx playwright install chromium` once, and `gh` for --edit. Never force-pushes.
import { execFileSync } from "node:child_process";
import { mkdtempSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { expect } from "@playwright/test";
import { chromium } from "playwright";
import {
  MOCK_PORTS,
  VIEWPORTS,
  contextOptions,
  preparePage,
  settle,
} from "../e2e/browser.ts";
import { defaultLeague } from "../src/mock/fixtures/leagues.ts";
import { featuredPlayer } from "../src/mock/fixtures/players.ts";
import { startMockServer } from "./mock-server.mjs";
import {
  parseArgs,
  publishScreenshots,
  repoSlug,
  screenshotsMarkdown,
  withScreenshots,
} from "./pr-screens-lib.mjs";

const webDir = path.join(path.dirname(fileURLToPath(import.meta.url)), "..");
const repoRoot = path.join(webDir, "..");

const THEMES = ["light", "dark"];

// The pages come from the mock fixtures, so renaming one fails here. Each `ready` waits for
// content that only renders once the page's data has loaded.
const searchTerm = featuredPlayer.fullName.split(" ").at(-1)?.toLowerCase();
const STANDARD_PAGES = [
  {
    name: "home",
    group: "Home",
    route: "/",
    ready: async (page) => {
      await Promise.all(
        ["Worth adding", /quiet on Sleeper/].map((name) =>
          expect(
            page.getByRole("region", { name }).getByRole("listitem").first(),
          ).toBeVisible(),
        ),
      );
    },
  },
  {
    name: "teams",
    group: "Teams",
    route: `/league/${defaultLeague.provider}/${defaultLeague.leagueId}`,
    ready: async (page) => {
      await expect(
        page.getByRole("region", { name: "Your team" }),
      ).toBeVisible();
      await expect(
        page
          .getByRole("region", { name: "Around the league" })
          .getByRole("listitem")
          .first(),
      ).toBeVisible();
    },
  },
  {
    name: "market-waiver-ranks",
    group: "Market, Waiver ranks",
    route: "/trending",
    ready: async (page) => {
      await expect(page.getByRole("region", { name: "RB" })).toBeVisible();
      await settle(page);
    },
  },
  {
    name: "market-rising",
    group: "Market, Rising",
    route: "/trending",
    ready: async (page) => {
      await page.getByRole("button", { name: "Rising" }).click();
      await expect(
        page.getByRole("region", { name: "You could add" }),
      ).toBeVisible();
      await settle(page);
    },
  },
  {
    name: "market-falling",
    group: "Market, Falling",
    route: "/trending",
    ready: async (page) => {
      await page.getByRole("button", { name: "Falling" }).click();
      await expect(
        page.getByRole("region", { name: "On your teams" }),
      ).toBeVisible();
      await settle(page);
    },
  },
  {
    name: "players",
    group: "Players",
    route: `/player?q=${searchTerm}`,
    ready: async (page) => {
      const results = page.getByRole("list", { name: "Search results" });
      await expect(results).toContainText(featuredPlayer.fullName);
      // League columns hold a "Checking" placeholder until ownership and rosters have loaded.
      await expect(results).not.toContainText("Checking");
    },
  },
  {
    name: "player-detail",
    group: "Player detail",
    route: `/player?playerId=${featuredPlayer.playerId}`,
    ready: async (page) => {
      await expect(
        page.getByRole("heading", { level: 2, name: featuredPlayer.fullName }),
      ).toBeVisible();
      // Each league row holds "Checking" until ownership and rosters have loaded.
      const leagues = page.getByRole("region", {
        name: "In your leagues",
        exact: true,
      });
      await expect(leagues.getByRole("listitem").first()).toBeVisible();
      await expect(leagues).not.toContainText("Checking");
    },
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
      ready: async () => {},
    })),
  ];
  return pages.flatMap((p) =>
    Object.entries(VIEWPORTS).flatMap(([vpName, size]) =>
      THEMES.map((theme) => ({
        name: p.name,
        group: p.group,
        route: p.route,
        ready: p.ready,
        size,
        theme,
        file: `${p.name}-${vpName}-${theme}.png`,
        caption: `${p.group}, ${vpName}, ${theme}`,
      })),
    ),
  );
}

async function capture(browser, base, job, outDir) {
  const ctx = await browser.newContext(contextOptions(job.size, job.theme));
  try {
    const page = await ctx.newPage();
    const problems = await preparePage(page, {
      theme: job.theme,
      pinClock: true,
      allowApiErrors: false,
    });
    await page.goto(`${base}${job.route}`);
    await settle(page);
    await job.ready(page);
    if (problems.length > 0)
      throw new Error(`${job.file}: ${problems.join("; ")}`);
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
  const server = await startMockServer(MOCK_PORTS.screens);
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
  }
  console.log(block);
}

await main();
