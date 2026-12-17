// Single source of truth for frontend verification. CI's Frontend job and local runs both call
// `npm run verify`. Steps run in CI order and stop at the first failure. No gate is ever
// skipped: without a ratchet base it fails before the first step. Without `web/node_modules` it
// stops before the first step and names `npm ci` as the fix, rather than failing later on a
// missing tool.
import { spawnSync } from "node:child_process";
import { existsSync } from "node:fs";
import { fileURLToPath } from "node:url";
import path from "node:path";

const webDir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const repoRoot = path.resolve(webDir, "..");

// GitHub Actions workflow commands: group each step's output and annotate failures.
const inActions = process.env.GITHUB_ACTIONS === "true";

// `.bin` rather than the folder itself: an empty or half-installed node_modules has no tools.
if (!existsSync(path.join(webDir, "node_modules", ".bin"))) {
  const reason = "web/node_modules is missing or incomplete";
  if (process.env.CI) {
    console.error(`\nFAILED: ${reason}; CI must run \`npm ci\` before verify`);
    if (inActions) {
      console.log(`::error title=Verify: dependencies missing::${reason}`);
    }
  } else {
    console.error(
      `\n${reason}. Run \`npm ci\` in web/, then \`npm run verify\` again.`,
    );
  }
  process.exit(1);
}

// The ratchet needs a base. VERIFY_BASE_REF wins, then FACTORY_DIFF_BASE; with neither, the ratchet
// uses its own merge-base with origin/main, so that ref must exist. With no base at all, fail now
// rather than after a long build, and never report a pass that skipped the ratchet.
const baseRef =
  process.env.VERIFY_BASE_REF || process.env.FACTORY_DIFF_BASE || null;
const hasOriginMain =
  spawnSync("git", ["rev-parse", "--verify", "--quiet", "origin/main"], {
    cwd: repoRoot,
  }).status === 0;

if (!baseRef && !hasOriginMain) {
  const reason =
    "no base for the complexity ratchet: VERIFY_BASE_REF and FACTORY_DIFF_BASE are unset and there is no origin/main ref";
  console.error(
    `\nFAILED: ${reason}. Set VERIFY_BASE_REF=<base commit> or run \`git fetch origin\`, then run verify again.`,
  );
  if (inActions) {
    console.log(`::error title=Verify: no ratchet base::${reason}`);
  }
  process.exit(1);
}

const steps = [
  { name: "Lint", cmd: ["npm", "run", "lint"] },
  { name: "Format check", cmd: ["npm", "run", "format:check"] },
  { name: "Build", cmd: ["npm", "run", "build"] },
  { name: "Test", cmd: ["npm", "run", "test:run"] },
  {
    name: "Complexity ratchet unit tests",
    cmd: [
      "node",
      "--test",
      ".github/complexity-ratchet-web/comparer.test.mjs",
      ".github/complexity-ratchet-web/oxlint-adapter.test.mjs",
      ".github/complexity-ratchet-web/ratchet.test.mjs",
    ],
    cwd: repoRoot,
  },
  {
    name: "Complexity ratchet (touched code)",
    cmd: [
      "node",
      ".github/complexity-ratchet-web/ratchet.mjs",
      ...(baseRef ? ["--base", baseRef] : []),
    ],
    cwd: repoRoot,
  },
];

for (const step of steps) {
  if (inActions) console.log(`::group::${step.name}`);
  console.log(`\n== ${step.name}: ${step.cmd.join(" ")}`);
  const [bin, ...args] = step.cmd;
  const result = spawnSync(bin, args, {
    cwd: step.cwd ?? webDir,
    stdio: "inherit",
  });
  if (inActions) console.log("::endgroup::");
  if (result.status !== 0) {
    const code = result.status ?? 1;
    console.error(`\nverify FAILED at: ${step.name}`);
    if (inActions) {
      console.log(
        `::error title=Verify: ${step.name} failed::${step.cmd.join(" ")} exited ${code}`,
      );
    }
    process.exit(code);
  }
}

console.log("\nverify passed: all steps ran");
