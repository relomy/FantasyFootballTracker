import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { waiverLabel } from "./waivers";

// Fixed zone so local day names and times are known values (Pacific, UTC-8 in December).
beforeEach(() => vi.stubEnv("TZ", "America/Los_Angeles"));
afterEach(() => vi.unstubAllEnvs());

const NOW = new Date("2026-12-05T18:00:00Z"); // Sat Dec 5, 10:00 AM Pacific

describe("waiverLabel", () => {
  it("names the local day when the player clears within 7 days", () => {
    // 08:00 UTC Monday is 12:00 AM Monday Pacific.
    const l = waiverLabel("2026-12-07T08:00:00+00:00", NOW);
    expect(l.short).toBe("W · Mon");
    expect(l.full).toBe("On waivers until Mon, Dec 7, 12:00 AM");
  });

  it("uses the local day, not the UTC day", () => {
    // 05:00 UTC Sunday is still Saturday evening in Pacific time.
    expect(waiverLabel("2026-12-06T05:00:00Z", NOW).short).toBe("W · Sat");
  });

  it("uses the date when the clear time is 7 or more days away", () => {
    const l = waiverLabel("2026-12-14T20:00:00Z", NOW);
    expect(l.short).toBe("W · Dec 14");
    expect(l.full).toBe("On waivers until Mon, Dec 14, 12:00 PM");
  });

  it("says the clear time is unknown when the server sends none", () => {
    expect(waiverLabel(undefined, NOW)).toEqual({
      short: "W",
      full: "On waivers, clear time unknown",
    });
  });
});
