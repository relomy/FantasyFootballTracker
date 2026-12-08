// Single source of truth for frontend verification. CI's Frontend job and local runs both call
// `npm run verify`. Steps run in CI order and stop at the first failure. A step that cannot run
// is reported by name as SKIPPED locally. In CI (when `CI` is set) it fails instead, so a gate
// is never dropped silently. Without `web/node_modules` it stops before the first step and names
// `npm ci` as the fix, rather than failing later on a missing tool.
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

// VERIFY_BASE_REF names the ratchet's base commit where no origin/main exists (a remote-less
// clone, such as an agent sandbox). Unset, the ratchet uses its merge-base with origin/main.
const baseRef = process.env.VERIFY_BASE_REF || null;
const hasOriginMain =
  spawnSync("git", ["rev-parse", "--verify", "--quiet", "origin/main"], {
    cwd: repoRoot,
  }).status === 0;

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
    skipIf:
      !baseRef &&
      !hasOriginMain &&
      "no origin/main ref; run `git fetch origin` or set VERIFY_BASE_REF to enable",
  },
];

const skipped = [];
for (const step of steps) {
  if (step.skipIf) {
    if (process.env.CI) {
      console.error(`\nFAILED: ${step.name} cannot run in CI (${step.skipIf})`);
      if (inActions) {
        console.log(
          `::error title=Verify: ${step.name} cannot run in CI::${step.skipIf}`,
        );
      }
      process.exit(1);
    }
    console.log(`\n== SKIPPED: ${step.name} (${step.skipIf})`);
    skipped.push(step.name);
    continue;
  }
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

if (skipped.length > 0) {
  console.error(`\nverify passed with SKIPPED steps: ${skipped.join(", ")}`);
} else {
  console.log("\nverify passed: all steps ran");
}
