import { readFileSync } from "node:fs";
import { resolve } from "node:path";
import { assert, describe, expect, it } from "vitest";
import { INJURY_CODES, injuryOf } from "./injury";

// tests/fixtures/injury-status.json is the shared table; the backend's InjuryVocabularyTests
// asserts the same file, so the two vocabularies cannot drift apart.
type Row = { sleeper: string; code: string; severity: string; label: string };
const ROW_KEYS = ["sleeper", "code", "severity", "label"] as const;
const isRow = (v: unknown): v is Row =>
  typeof v === "object" &&
  v !== null &&
  ROW_KEYS.every(
    (key) => typeof Object.getOwnPropertyDescriptor(v, key)?.value === "string",
  );
const parsed: unknown = JSON.parse(
  readFileSync(
    resolve(__dirname, "../../../tests/fixtures/injury-status.json"),
    "utf8",
  ),
);
assert(
  Array.isArray(parsed) && parsed.every(isRow),
  "injury-status.json must be an array of { sleeper, code, severity, label } strings",
);
const rows: Row[] = parsed;

describe("injury vocabulary", () => {
  it.each(rows)("$code is $label ($severity)", ({ code, label, severity }) => {
    expect(injuryOf(code)).toEqual({ code, label, severity });
  });

  it("knows exactly the codes in the shared fixture", () => {
    expect([...INJURY_CODES].toSorted()).toEqual(
      rows.map((r) => r.code).toSorted(),
    );
  });
});
