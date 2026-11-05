// Single source of truth for frontend verification. CI's Frontend job and local runs both call
// `npm run verify`. Steps run in CI order and stop at the first failure. A step that cannot run
// is reported by name as SKIPPED locally. In CI (when `CI` is set) it fails instead, so a gate
// is never dropped silently.
import { spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";
import path from "node:path";

const webDir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const repoRoot = path.resolve(webDir, "..");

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
    cmd: ["node", "--test", ".github/complexity-ratchet-web/comparer.test.mjs"],
    cwd: repoRoot,
  },
  {
    name: "Complexity ratchet (touched code)",
    cmd: ["node", ".github/complexity-ratchet-web/ratchet.mjs"],
    cwd: repoRoot,
    skipIf:
      !hasOriginMain && "no origin/main ref; run `git fetch origin` to enable",
  },
];

// GitHub Actions workflow commands: group each step's output and annotate failures.
const inActions = process.env.GITHUB_ACTIONS === "true";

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
