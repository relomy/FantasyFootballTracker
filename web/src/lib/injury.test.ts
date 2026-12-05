import { readFileSync } from "node:fs";
import { resolve } from "node:path";
import { describe, expect, it } from "vitest";
import { INJURY_CODES, injuryOf } from "./injury";

// tests/fixtures/injury-status.json is the shared table; the backend's InjuryVocabularyTests
// asserts the same file, so the two vocabularies cannot drift apart.
type Row = { sleeper: string; code: string; severity: string; label: string };
const rows: Row[] = JSON.parse(
  readFileSync(
    resolve(__dirname, "../../../tests/fixtures/injury-status.json"),
    "utf8",
  ),
);

describe("injury vocabulary", () => {
  it.each(rows)("$code is $label ($severity)", ({ code, label, severity }) => {
    expect(injuryOf(code)).toEqual({ code, label, severity });
  });

  it("knows exactly the codes in the shared fixture", () => {
    expect([...INJURY_CODES].sort()).toEqual(rows.map((r) => r.code).sort());
  });
});
