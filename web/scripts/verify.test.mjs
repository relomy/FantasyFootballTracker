import { spawnSync } from "node:child_process";
import { cpSync, mkdirSync, mkdtempSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { afterEach, beforeEach, describe, expect, it } from "vitest";

const verifySource = path.join(
  path.dirname(fileURLToPath(import.meta.url)),
  "verify.mjs",
);

let repo;

// A throwaway repo laid out like the real one, with every step reduced to a no-op and a ratchet
// that only echoes its arguments, so the test sees which base verify hands over without a build.
function makeRepo() {
  repo = mkdtempSync(path.join(tmpdir(), "verify-test-"));
  const web = path.join(repo, "web");
  mkdirSync(path.join(web, "scripts"), { recursive: true });
  mkdirSync(path.join(web, "node_modules", ".bin"), { recursive: true });
  cpSync(verifySource, path.join(web, "scripts", "verify.mjs"));
  const noop = "node -e 0";
  writeFileSync(
    path.join(web, "package.json"),
    JSON.stringify({
      name: "fake-web",
      scripts: {
        lint: noop,
        "format:check": noop,
        build: noop,
        "test:run": noop,
      },
    }),
  );
  const ratchetDir = path.join(repo, ".github", "complexity-ratchet-web");
  mkdirSync(ratchetDir, { recursive: true });
  for (const name of [
    "comparer.test.mjs",
    "oxlint-adapter.test.mjs",
    "ratchet.test.mjs",
  ]) {
    writeFileSync(path.join(ratchetDir, name), "");
  }
  writeFileSync(
    path.join(ratchetDir, "ratchet.mjs"),
    'console.log("RATCHET_ARGS " + JSON.stringify(process.argv.slice(2)));\n',
  );
  const git = (...args) =>
    spawnSync("git", args, { cwd: repo, encoding: "utf8" });
  git("init", "-q");
  git("add", "-A");
  git(
    "-c",
    "user.name=t",
    "-c",
    "user.email=t@example.com",
    "commit",
    "-q",
    "-m",
    "init",
  );
  return git;
}

function runVerify(env = {}) {
  const clean = { ...process.env };
  for (const key of [
    "CI",
    "GITHUB_ACTIONS",
    "VERIFY_BASE_REF",
    "FACTORY_DIFF_BASE",
  ]) {
    delete clean[key];
  }
  const result = spawnSync(
    process.execPath,
    [path.join(repo, "web", "scripts", "verify.mjs")],
    {
      cwd: path.join(repo, "web"),
      env: { ...clean, ...env },
      encoding: "utf8",
    },
  );
  return {
    status: result.status,
    output: `${result.stdout}${result.stderr}`,
  };
}

function ratchetArgs(output) {
  const line = output.split("\n").find((l) => l.startsWith("RATCHET_ARGS "));
  return line ? JSON.parse(line.slice("RATCHET_ARGS ".length)) : null;
}

describe("verify ratchet base", () => {
  let git;
  beforeEach(() => {
    git = makeRepo();
  });
  afterEach(() => {
    rmSync(repo, { recursive: true, force: true });
  });

  it("fails before any step when no base resolves, naming the variables", () => {
    const { status, output } = runVerify();
    expect(status).not.toBe(0);
    expect(output).toContain("VERIFY_BASE_REF");
    expect(output).toContain("FACTORY_DIFF_BASE");
    expect(output).not.toContain("== Lint");
    expect(output).not.toContain("SKIPPED");
  });

  it("uses FACTORY_DIFF_BASE when it is the only base set", () => {
    const { status, output } = runVerify({ FACTORY_DIFF_BASE: "abc123" });
    expect(status).toBe(0);
    expect(ratchetArgs(output)).toEqual(["--base", "abc123"]);
  });

  it("prefers VERIFY_BASE_REF over FACTORY_DIFF_BASE", () => {
    const { status, output } = runVerify({
      VERIFY_BASE_REF: "wins",
      FACTORY_DIFF_BASE: "loses",
    });
    expect(status).toBe(0);
    expect(ratchetArgs(output)).toEqual(["--base", "wins"]);
  });

  it("runs the ratchet with its own merge-base default when only origin/main exists", () => {
    git("update-ref", "refs/remotes/origin/main", "HEAD");
    const { status, output } = runVerify();
    expect(status).toBe(0);
    expect(ratchetArgs(output)).toEqual([]);
    expect(output).not.toContain("SKIPPED");
  });
});
