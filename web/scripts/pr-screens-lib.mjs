// Helpers for pr-screens.mjs: argument parsing, the Screenshots Markdown, and publishing images to
// the `pr-screenshots` branch through a temporary worktree (the current checkout never switches).
// The repo is private and GitHub's API cannot upload attachments, so images live on that orphan
// branch under pr-<number>/ and the PR body links them with `?raw=true`.
import { execFileSync, spawnSync } from "node:child_process";
import {
  copyFileSync,
  mkdirSync,
  mkdtempSync,
  readdirSync,
  rmSync,
} from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";

export const BRANCH = "pr-screenshots";
const REMOTE = "origin";
const MAX_RETRIES = 3;

/** `<pr> [route...] [--edit] [--dry-run]`; routes start with "/". Throws on anything else. */
export function parseArgs(argv) {
  const flags = new Set(["--edit", "--dry-run"]);
  const rest = argv.filter((a) => !flags.has(a));
  const [pr, ...routes] = rest;
  if (!/^[1-9]\d*$/.test(pr ?? ""))
    throw new Error(
      "Usage: npm run pr:screens -- <pr-number> [/route ...] [--edit] [--dry-run]",
    );
  if (argv.includes("--edit") && argv.includes("--dry-run"))
    throw new Error(
      "--edit and --dry-run cannot be combined: a dry run pushes no images, so the body would link missing files",
    );
  const bad = routes.find((r) => !r.startsWith("/"));
  if (bad !== undefined)
    throw new Error(`Extra routes start with "/", got "${bad}"`);
  return {
    prNumber: Number(pr),
    routes,
    edit: argv.includes("--edit"),
    dryRun: argv.includes("--dry-run"),
  };
}

/** `owner/repo` from a GitHub remote URL (https or ssh). */
export function repoSlug(remoteUrl) {
  const m = /github\.com[:/]([^/]+\/[^/]+?)(?:\.git)?\/?$/.exec(
    remoteUrl.trim(),
  );
  if (!m?.[1]) throw new Error(`Not a GitHub remote: ${remoteUrl}`);
  return m[1];
}

export const rawUrl = (slug, prNumber, file) =>
  `https://github.com/${slug}/blob/${BRANCH}/pr-${prNumber}/${file}?raw=true`;

/**
 * The "## Screenshots" section. `shots` are `{ group, caption, file }`; each group gets a
 * heading, in first-seen order.
 */
export function screenshotsMarkdown({ slug, prNumber, shots }) {
  const groups = new Map();
  for (const s of shots)
    groups.set(s.group, [...(groups.get(s.group) ?? []), s]);
  const body = [...groups].map(
    ([group, items]) =>
      `### ${group}\n\n${items
        .map((s) => `![${s.caption}](${rawUrl(slug, prNumber, s.file)})`)
        .join("\n")}`,
  );
  return `## Screenshots\n\n${body.join("\n\n")}\n`;
}

/**
 * The PR body with its Screenshots section replaced by `block`; with none, the block goes before
 * Evidence, else before Merge Danger, else at the end.
 */
export function withScreenshots(body, block) {
  const section = /^## Screenshots[ \t]*\n[\s\S]*?(?=^## |(?![\s\S]))/m;
  if (section.test(body)) return body.replace(section, `${block}\n`);
  const before = /^## (?:Evidence|Merge Danger)[ \t]*$/m.exec(body);
  if (before)
    return `${body.slice(0, before.index)}${block}\n${body.slice(before.index)}`;
  return `${body.trimEnd()}\n\n${block}`;
}

const GIT_FLAGS = [
  "-c",
  "core.hooksPath=/dev/null",
  "-c",
  "commit.gpgsign=false",
];

/** Runs git; throws with its stderr on failure. */
function git(args, cwd) {
  try {
    return execFileSync("git", [...GIT_FLAGS, ...args], {
      cwd,
      encoding: "utf8",
      stdio: ["ignore", "pipe", "pipe"],
    });
  } catch (e) {
    const detail = e.stderr?.toString().trim() ?? e.message;
    throw new Error(`git ${args.join(" ")} failed: ${detail}`, { cause: e });
  }
}

/** Fetches the shared branch; its commit, or null when the remote has none yet. */
function remoteHead(repoRoot) {
  const found = spawnSync(
    "git",
    ["ls-remote", "--exit-code", "--heads", REMOTE, BRANCH],
    { cwd: repoRoot, encoding: "utf8" },
  );
  if (found.status === 2) return null;
  if (found.status !== 0)
    throw new Error(`git ls-remote ${REMOTE} failed: ${found.stderr.trim()}`);
  git(
    [
      "fetch",
      "-q",
      REMOTE,
      `+refs/heads/${BRANCH}:refs/remotes/${REMOTE}/${BRANCH}`,
    ],
    repoRoot,
  );
  return git(["rev-parse", `${REMOTE}/${BRANCH}`], repoRoot).trim();
}

/**
 * Pushes HEAD to the shared branch, never forcing. A push the remote rejects because someone
 * else advanced the branch is fetched, rebased and retried; any other failure is thrown.
 */
function pushWithRetry({ worktree, repoRoot, base, attempt, beforePush }) {
  beforePush?.(attempt);
  try {
    git(["push", "-q", REMOTE, `HEAD:refs/heads/${BRANCH}`], worktree);
  } catch (error) {
    const head = attempt < MAX_RETRIES ? remoteHead(repoRoot) : null;
    if (head === null || head === base) throw error;
    try {
      git(["rebase", `${REMOTE}/${BRANCH}`], worktree);
    } catch (conflict) {
      git(["rebase", "--abort"], worktree);
      throw conflict;
    }
    pushWithRetry({
      worktree,
      repoRoot,
      base: head,
      attempt: attempt + 1,
      beforePush,
    });
  }
}

/**
 * Replaces the files in pr-<number>/ on the shared branch with `files` (`{ name, path }`); subfolders
 * (the factory's pr-<number>/<run-id>/) stay. Creates the orphan
 * branch when the remote has none. Returns `{ changed }`; false when the images were identical.
 * `beforePush(attempt)` is a test seam for a racing push.
 */
export function publishScreenshots({ repoRoot, prNumber, files, beforePush }) {
  const tmp = mkdtempSync(path.join(tmpdir(), "pr-screens-"));
  const worktree = path.join(tmp, "wt");
  const orphan = `pr-screens-tmp-${process.pid}`;
  let added = false;
  try {
    const base = remoteHead(repoRoot);
    git(
      ["worktree", "add", "-q", "--detach", worktree, base ?? "HEAD"],
      repoRoot,
    );
    added = true;
    if (base === null) {
      git(["checkout", "-q", "--orphan", orphan], worktree);
      git(["rm", "-rfq", "--ignore-unmatch", "."], worktree);
    }
    const dirName = `pr-${prNumber}`;
    const dir = path.join(worktree, dirName);
    mkdirSync(dir, { recursive: true });
    for (const entry of readdirSync(dir, { withFileTypes: true }))
      if (!entry.isDirectory()) rmSync(path.join(dir, entry.name));
    for (const f of files) copyFileSync(f.path, path.join(dir, f.name));
    git(["add", "-A", "--", dirName], worktree);
    if (git(["status", "--porcelain"], worktree).trim() === "")
      return { changed: false };
    git(["commit", "-q", "-m", `Screenshots for PR #${prNumber}`], worktree);
    pushWithRetry({ worktree, repoRoot, base, attempt: 0, beforePush });
    return { changed: true };
  } finally {
    if (added)
      spawnSync("git", ["worktree", "remove", "--force", worktree], {
        cwd: repoRoot,
      });
    rmSync(tmp, { recursive: true, force: true });
    spawnSync("git", ["worktree", "prune"], { cwd: repoRoot });
    spawnSync("git", ["branch", "-D", orphan], { cwd: repoRoot });
  }
}
