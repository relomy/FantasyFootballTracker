import { describe, expect, it } from "vitest";
import { toToasterTheme } from "./toasterTheme";

describe("toToasterTheme", () => {
  it.each(["light", "dark", "system"])("keeps %s", (theme) => {
    expect(toToasterTheme(theme)).toBe(theme);
  });

  it.each(["", "sepia", "Dark"])("falls back to system for %j", (theme) => {
    expect(toToasterTheme(theme)).toBe("system");
  });
});
