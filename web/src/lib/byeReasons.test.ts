import { describe, expect, it } from "vitest";
import type { ByeReason } from "@/types/dtos";
import { BYE_REASON_LABEL } from "./byeReasons";

describe("BYE_REASON_LABEL", () => {
  it("labels every reason", () => {
    const reasons: ByeReason[] = ["readFailed", "teamUnmatched"];
    for (const r of reasons) expect(BYE_REASON_LABEL[r]).toMatch(/\S/);
    expect(Object.keys(BYE_REASON_LABEL).toSorted()).toEqual(
      [...reasons].toSorted(),
    );
  });

  it("gives each reason its own label", () => {
    expect(new Set(Object.values(BYE_REASON_LABEL)).size).toBe(2);
  });
});
