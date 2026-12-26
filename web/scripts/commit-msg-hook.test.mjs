import { spawnSync } from "node:child_process";
import { cpSync, mkdirSync, mkdtempSync, rmSync, symlinkSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { afterEach, beforeEach, describe, expect, it } from "vitest";

const webDir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const hook = path.resolve(webDir, "..", ".githooks", "commit-msg");

let repo;

function git(...args) {
  return spawnSync("git", args, { cwd: repo, encoding: "utf8" });
}

function commit(subject) {
  return git("commit", "--allow-empty", "-m", subject);
}

function install() {
  mkdirSync(path.join(repo, "web"));
  symlinkSync(
    path.join(webDir, "node_modules"),
    path.join(repo, "web", "node_modules"),
  );
}

// The rule itself is tested in ts-standard; this covers only the wiring.
describe("commit-msg hook", () => {
  beforeEach(() => {
    repo = mkdtempSync(path.join(tmpdir(), "commit-msg-test-"));
    mkdirSync(path.join(repo, ".githooks"));
    cpSync(hook, path.join(repo, ".githooks", "commit-msg"));
    git("init", "-q");
    git("config", "core.hooksPath", ".githooks");
    git("config", "user.name", "test");
    git("config", "user.email", "test@example.com");
    git("config", "commit.gpgsign", "false");
  });

  afterEach(() => {
    rmSync(repo, { recursive: true, force: true });
  });

  it("accepts a good subject and rejects a bad one", () => {
    install();

    expect(commit("build: bump thing").status).toBe(0);

    const rejected = commit("Add thing");
    expect(rejected.status).not.toBe(0);
    expect(rejected.stderr).toContain("type(scope): lowercase summary");
  });

  it("rejects every commit and names the fix when web/ is not installed", () => {
    const rejected = commit("feat: add thing");
    expect(rejected.status).not.toBe(0);
    expect(rejected.stderr).toContain("npm ci --prefix web");
  });
});
