import { execFileSync } from "node:child_process";
import {
  existsSync,
  mkdirSync,
  mkdtempSync,
  readdirSync,
  rmSync,
  writeFileSync,
} from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
  BRANCH,
  parseArgs,
  publishScreenshots,
  rawUrl,
  repoSlug,
  screenshotsMarkdown,
  withScreenshots,
} from "./pr-screens-lib.mjs";

describe("parseArgs", () => {
  it("takes a PR number, extra routes and flags", () => {
    expect(
      parseArgs(["187", "/player?playerId=m-1", "--edit", "/trending"]),
    ).toEqual({
      prNumber: 187,
      routes: ["/player?playerId=m-1", "/trending"],
      edit: true,
      dryRun: false,
    });
  });

  it("rejects a missing or non-numeric PR number and a route without a slash", () => {
    expect(() => parseArgs([])).toThrow(/Usage/);
    expect(() => parseArgs(["abc"])).toThrow(/Usage/);
    expect(() => parseArgs(["0"])).toThrow(/Usage/);
    expect(() => parseArgs(["5", "trending"])).toThrow(/start with "\/"/);
  });

  it("rejects --edit with --dry-run before anything is captured", () => {
    expect(() => parseArgs(["5", "--edit", "--dry-run"])).toThrow(
      /cannot be combined/,
    );
    expect(parseArgs(["5", "--dry-run"]).dryRun).toBe(true);
    expect(parseArgs(["5", "--edit"]).edit).toBe(true);
  });
});

describe("repoSlug and rawUrl", () => {
  it("reads owner/repo from https and ssh remotes", () => {
    expect(repoSlug("https://github.com/acme/widgets.git\n")).toBe(
      "acme/widgets",
    );
    expect(repoSlug("git@github.com:acme/widgets.git")).toBe("acme/widgets");
    expect(repoSlug("https://github.com/acme/widgets")).toBe("acme/widgets");
    expect(() => repoSlug("/tmp/elsewhere.git")).toThrow(/Not a GitHub/);
  });

  it("links the raw image on the pr-screenshots branch", () => {
    expect(rawUrl("acme/widgets", 7, "market-phone-dark.png")).toBe(
      "https://github.com/acme/widgets/blob/pr-screenshots/pr-7/market-phone-dark.png?raw=true",
    );
  });
});

describe("screenshotsMarkdown", () => {
  it("groups images under a heading each, in first-seen order", () => {
    const md = screenshotsMarkdown({
      slug: "acme/widgets",
      prNumber: 7,
      shots: [
        { group: "Market", caption: "Market, phone, light", file: "a.png" },
        { group: "My team", caption: "My team, phone, light", file: "b.png" },
        { group: "Market", caption: "Market, phone, dark", file: "c.png" },
      ],
    });
    expect(md).toBe(
      [
        "## Screenshots",
        "",
        "### Market",
        "",
        "![Market, phone, light](https://github.com/acme/widgets/blob/pr-screenshots/pr-7/a.png?raw=true)",
        "![Market, phone, dark](https://github.com/acme/widgets/blob/pr-screenshots/pr-7/c.png?raw=true)",
        "",
        "### My team",
        "",
        "![My team, phone, light](https://github.com/acme/widgets/blob/pr-screenshots/pr-7/b.png?raw=true)",
        "",
      ].join("\n"),
    );
  });
});

describe("withScreenshots", () => {
  const block = "## Screenshots\n\n### New\n";

  it("replaces an existing Screenshots section and keeps the rest", () => {
    const body =
      "## Summary\n\nx\n\n## Screenshots\n\n### Old\n\n![o](u)\n\n## Evidence\n\ny\n";
    expect(withScreenshots(body, block)).toBe(
      "## Summary\n\nx\n\n## Screenshots\n\n### New\n\n## Evidence\n\ny\n",
    );
  });

  it("replaces a Screenshots section that ends the body", () => {
    expect(
      withScreenshots("## Summary\n\nx\n\n## Screenshots\n\n### Old\n", block),
    ).toBe("## Summary\n\nx\n\n## Screenshots\n\n### New\n\n");
  });

  it("inserts before Evidence, else before Merge Danger, else at the end", () => {
    expect(withScreenshots("## Summary\n\nx\n\n## Evidence\n\ny", block)).toBe(
      "## Summary\n\nx\n\n## Screenshots\n\n### New\n\n## Evidence\n\ny",
    );
    expect(
      withScreenshots("## Summary\n\nx\n\n## Merge Danger\n\nz", block),
    ).toBe(
      "## Summary\n\nx\n\n## Screenshots\n\n### New\n\n## Merge Danger\n\nz",
    );
    expect(withScreenshots("## Summary\n\nx\n", block)).toBe(
      "## Summary\n\nx\n\n## Screenshots\n\n### New\n",
    );
  });
});

const git = (cwd, ...args) =>
  execFileSync("git", args, { cwd, encoding: "utf8" }).trim();

describe("publishScreenshots", () => {
  let root;
  let origin;
  let work;
  let images;

  function cloneOf(name) {
    const dir = path.join(root, name);
    git(root, "clone", "-q", origin, dir);
    return dir;
  }

  function image(name, text) {
    const file = path.join(images, name);
    writeFileSync(file, text);
    return { name, path: file };
  }

  const remoteFiles = () =>
    git(root, "--git-dir", origin, "ls-tree", "-r", "--name-only", BRANCH)
      .split("\n")
      .filter(Boolean);

  beforeEach(() => {
    vi.stubEnv("GIT_CONFIG_GLOBAL", "/dev/null");
    vi.stubEnv("GIT_CONFIG_SYSTEM", "/dev/null");
    vi.stubEnv("GIT_AUTHOR_NAME", "Test");
    vi.stubEnv("GIT_AUTHOR_EMAIL", "test@example.invalid");
    vi.stubEnv("GIT_COMMITTER_NAME", "Test");
    vi.stubEnv("GIT_COMMITTER_EMAIL", "test@example.invalid");
    root = mkdtempSync(path.join(tmpdir(), "pr-screens-test-"));
    origin = path.join(root, "origin.git");
    git(root, "init", "-q", "--bare", "-b", "main", origin);
    work = path.join(root, "seed");
    mkdirSync(work);
    git(work, "init", "-q", "-b", "main");
    git(work, "remote", "add", "origin", origin);
    writeFileSync(path.join(work, "README.md"), "code\n");
    git(work, "add", ".");
    git(work, "commit", "-q", "-m", "init");
    git(work, "push", "-q", "origin", "main");
    images = path.join(root, "images");
    mkdirSync(images);
  });

  afterEach(() => {
    vi.unstubAllEnvs();
    rmSync(root, { recursive: true, force: true });
  });

  it("creates an orphan pr-screenshots branch without touching the checkout", () => {
    const headBefore = git(work, "rev-parse", "HEAD");

    const result = publishScreenshots({
      repoRoot: work,
      prNumber: 1,
      files: [image("a.png", "one")],
    });

    expect(result).toEqual({ changed: true });
    expect(remoteFiles()).toEqual(["pr-1/a.png"]);
    expect(
      git(
        root,
        "--git-dir",
        origin,
        "rev-list",
        "--max-parents=0",
        BRANCH,
      ).split("\n"),
    ).toHaveLength(1);
    expect(git(work, "rev-parse", "HEAD")).toBe(headBefore);
    expect(git(work, "branch", "--show-current")).toBe("main");
    expect(git(work, "status", "--porcelain")).toBe("");
    expect(readdirSync(work).toSorted()).toEqual([".git", "README.md"]);
    expect(git(work, "worktree", "list").split("\n")).toHaveLength(1);
    expect(git(work, "branch", "--list", "pr-screens-tmp-*")).toBe("");
  });

  it("reuses an existing pr-screenshots branch and leaves other PRs' images alone", () => {
    publishScreenshots({
      repoRoot: work,
      prNumber: 1,
      files: [image("a.png", "one")],
    });
    const first = git(root, "--git-dir", origin, "rev-parse", BRANCH);

    publishScreenshots({
      repoRoot: work,
      prNumber: 2,
      files: [image("b.png", "two")],
    });

    expect(remoteFiles()).toEqual(["pr-1/a.png", "pr-2/b.png"]);
    expect(git(root, "--git-dir", origin, "rev-parse", `${BRANCH}~1`)).toBe(
      first,
    );
  });

  it("replaces a PR's images on a rerun and pushes nothing when they are unchanged", () => {
    publishScreenshots({
      repoRoot: work,
      prNumber: 1,
      files: [image("a.png", "one"), image("stale.png", "old")],
    });
    const head = git(root, "--git-dir", origin, "rev-parse", BRANCH);

    const same = publishScreenshots({
      repoRoot: work,
      prNumber: 1,
      files: [image("a.png", "one"), image("stale.png", "old")],
    });
    expect(same).toEqual({ changed: false });
    expect(git(root, "--git-dir", origin, "rev-parse", BRANCH)).toBe(head);

    publishScreenshots({
      repoRoot: work,
      prNumber: 1,
      files: [image("a.png", "uno")],
    });
    expect(remoteFiles()).toEqual(["pr-1/a.png"]);
    expect(git(root, "--git-dir", origin, "show", `${BRANCH}:pr-1/a.png`)).toBe(
      "uno",
    );
  });

  it("leaves a subfolder it did not write under pr-<n>/ untouched", () => {
    publishScreenshots({
      repoRoot: work,
      prNumber: 1,
      files: [image("a.png", "one"), image("stale.png", "old")],
    });
    const other = cloneOf("other");
    git(other, "checkout", "-q", BRANCH);
    mkdirSync(path.join(other, "pr-1", "run-7"));
    writeFileSync(path.join(other, "pr-1", "run-7", "f.png"), "factory");
    git(other, "add", ".");
    git(other, "commit", "-q", "-m", "factory run");
    git(other, "push", "-q", "origin", BRANCH);

    publishScreenshots({
      repoRoot: work,
      prNumber: 1,
      files: [image("a.png", "uno")],
    });

    expect(remoteFiles()).toEqual(["pr-1/a.png", "pr-1/run-7/f.png"]);
  });

  it("fetches, rebases and retries when another push wins the race, never forcing", () => {
    publishScreenshots({
      repoRoot: work,
      prNumber: 1,
      files: [image("a.png", "one")],
    });
    const other = cloneOf("other");
    const raced = [];

    publishScreenshots({
      repoRoot: work,
      prNumber: 2,
      files: [image("b.png", "two")],
      beforePush: (attempt) => {
        raced.push(attempt);
        if (attempt > 0) return;
        git(other, "fetch", "-q", "origin", BRANCH);
        git(other, "checkout", "-q", "-b", "mine", `origin/${BRANCH}`);
        mkdirSync(path.join(other, "pr-9"));
        writeFileSync(path.join(other, "pr-9", "c.png"), "three");
        git(other, "add", ".");
        git(other, "commit", "-q", "-m", "other agent");
        git(other, "push", "-q", "origin", `HEAD:${BRANCH}`);
      },
    });

    expect(raced).toEqual([0, 1]);
    expect(remoteFiles()).toEqual(["pr-1/a.png", "pr-2/b.png", "pr-9/c.png"]);
    const subjects = git(
      root,
      "--git-dir",
      origin,
      "log",
      "--format=%s",
      BRANCH,
    ).split("\n");
    expect(subjects).toContain("other agent");
    expect(subjects).toContain("Screenshots for PR #2");
  });

  it("creates the branch even when another agent creates it first", () => {
    const other = cloneOf("other");
    publishScreenshots({
      repoRoot: work,
      prNumber: 2,
      files: [image("b.png", "two")],
      beforePush: (attempt) => {
        if (attempt > 0) return;
        git(other, "checkout", "-q", "--orphan", "theirs");
        git(other, "rm", "-rfq", ".");
        mkdirSync(path.join(other, "pr-9"));
        writeFileSync(path.join(other, "pr-9", "c.png"), "three");
        git(other, "add", ".");
        git(other, "commit", "-q", "-m", "other agent");
        git(other, "push", "-q", "origin", `HEAD:${BRANCH}`);
      },
    });

    expect(remoteFiles()).toEqual(["pr-2/b.png", "pr-9/c.png"]);
  });

  it("throws, leaving no worktree behind, when the push fails for another reason", () => {
    publishScreenshots({
      repoRoot: work,
      prNumber: 1,
      files: [image("a.png", "one")],
    });
    const hook = path.join(origin, "hooks", "pre-receive");
    writeFileSync(hook, "#!/bin/sh\necho refused >&2\nexit 1\n", {
      mode: 0o755,
    });

    expect(() =>
      publishScreenshots({
        repoRoot: work,
        prNumber: 2,
        files: [image("b.png", "two")],
      }),
    ).toThrow(/refused/);
    expect(git(work, "worktree", "list").split("\n")).toHaveLength(1);
    expect(existsSync(hook)).toBe(true);
    expect(remoteFiles()).toEqual(["pr-1/a.png"]);
  });
});
