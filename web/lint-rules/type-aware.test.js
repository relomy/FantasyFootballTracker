import { spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";
import path from "node:path";
import { expect, it } from "vitest";

// Guards #157: an invalid tsconfig or a dropped `options.typeAware` once skipped every type-aware
// rule while `npm run lint` stayed green. This runs the real oxlint with web/.oxlintrc.json (via
// the fixture's extends) and web/tsconfig.json (via the fixture tsconfig's extends) against a
// floating promise that only type information can see.
const webDir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const fixtureDir = "lint-rules/fixtures/type-aware";

it("reports the fixture's floating promise through the type-aware rules", () => {
  const result = spawnSync(
    path.join(webDir, "node_modules", ".bin", "oxlint"),
    [
      "-c",
      `${fixtureDir}/oxlintrc.json`,
      "-f",
      "json",
      `${fixtureDir}/floating-promise.ts`,
    ],
    { cwd: webDir, encoding: "utf8" },
  );
  const output = `exit ${result.status}\n${result.stdout}\n${result.stderr}`;
  expect(result.error, output).toBeUndefined();

  const report = JSON.parse(result.stdout);
  const codes = report.diagnostics.map((diagnostic) => diagnostic.code);
  expect(codes, output).toEqual(["typescript(no-floating-promises)"]);
  // A warning would not fail `npm run lint`.
  expect(report.diagnostics[0].severity, output).toBe("error");
}, 60_000);
