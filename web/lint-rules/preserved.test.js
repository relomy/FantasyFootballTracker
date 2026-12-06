import { spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";
import path from "node:path";
import { expect, it } from "vitest";

// Guards #158: web/ extends ts-standard's presets, which do not ban `x!` or casts, and this repo's
// owned-by-me guard (check C, ADR-0005) is local. This lints deliberate violations with the real
// web/.oxlintrc.json (via the fixture's extends) and fails if any of these rules stops reporting.
const webDir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const fixtureDir = "lint-rules/fixtures/preserved";

it("still reports check C, non-null assertions, and casts outside tests", () => {
  const result = spawnSync(
    path.join(webDir, "node_modules", ".bin", "oxlint"),
    ["-c", `${fixtureDir}/oxlintrc.json`, "-f", "json", fixtureDir],
    { cwd: webDir, encoding: "utf8" },
  );
  const output = `exit ${result.status}\n${result.stdout}\n${result.stderr}`;
  expect(result.error, output).toBeUndefined();

  const report = JSON.parse(result.stdout);
  const found = report.diagnostics
    .map((d) => `${path.basename(d.filename)} ${d.code}`)
    .toSorted();
  expect(found, output).toEqual([
    "violations.test.ts eslint(no-restricted-properties)",
    "violations.test.ts typescript(no-non-null-assertion)",
    "violations.ts eslint(no-restricted-properties)",
    "violations.ts typescript(consistent-type-assertions)",
    "violations.ts typescript(no-non-null-assertion)",
  ]);
}, 60_000);
