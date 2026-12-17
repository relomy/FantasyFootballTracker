import { describe, expect, it } from "vitest";
import type { InjuryReason } from "@/types/dtos";
import { INJURY_REASON_LABEL } from "./injuryReasons";

describe("INJURY_REASON_LABEL", () => {
  it("labels every reason", () => {
    const reasons: InjuryReason[] = ["readFailed"];
    for (const r of reasons) expect(INJURY_REASON_LABEL[r]).toMatch(/\S/);
    expect(Object.keys(INJURY_REASON_LABEL).toSorted()).toEqual(
      [...reasons].toSorted(),
    );
  });
});
