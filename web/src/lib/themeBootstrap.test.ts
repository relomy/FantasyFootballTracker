import { readFileSync } from "node:fs";
import { resolve } from "node:path";
import { afterEach, assert, describe, expect, it, vi } from "vitest";
import { THEME_STORAGE_KEY, applyMode, readMode } from "./theme";

// The inline script in index.html runs before first paint; it must leave the
// document exactly as theme.ts would, or the app flashes the wrong theme.
const html = readFileSync(resolve(__dirname, "../../index.html"), "utf8");
const inline = /<script>([\s\S]*?)<\/script>/.exec(html)?.[1];
assert.isDefined(inline, "index.html has no inline theme script");

/** Runs index.html's inline script against the current document. */
const runInline = (): void => {
  // A script element would run in jsdom's own global and miss this file's stubs, so the script
  // runs as a function here. It takes no arguments and its result is unused, hence the type.
  // oxlint-disable-next-line typescript/no-implied-eval -- running the page's inline script as the browser would is what this test checks
  const script = new Function(inline) as () => void;
  script();
};

function snapshot() {
  const root = document.documentElement;
  return {
    theme: root.dataset.theme,
    dark: root.classList.contains("dark"),
    scheme: root.style.colorScheme,
    chrome: document
      .querySelector('meta[name="theme-color"]')
      ?.getAttribute("content"),
  };
}

function reset(prefersDark: boolean | "unsupported", value: string | null) {
  localStorage.clear();
  if (value !== null) localStorage.setItem(THEME_STORAGE_KEY, value);
  const root = document.documentElement;
  root.classList.remove("dark");
  delete root.dataset.theme;
  root.style.colorScheme = "";
  document.head.innerHTML = '<meta name="theme-color" content="#000000" />';
  vi.stubGlobal(
    "matchMedia",
    prefersDark === "unsupported"
      ? undefined
      : vi.fn().mockReturnValue({ matches: prefersDark }),
  );
}

describe("index.html theme bootstrap agrees with theme.ts", () => {
  afterEach(() => vi.unstubAllGlobals());

  const stored = ["light", "dark", "system", "purple", null] as const;
  const media = [true, false, "unsupported"] as const;
  for (const value of stored) {
    for (const prefersDark of media) {
      it(`stored ${String(value)}, prefersDark ${String(prefersDark)}`, () => {
        reset(prefersDark, value);
        runInline();
        const fromScript = snapshot();

        reset(prefersDark, value);
        applyMode(readMode());
        expect(fromScript).toEqual(snapshot());
      });
    }
  }

  it("follows the OS with nothing stored and writes nothing", () => {
    reset(false, null);
    runInline();
    expect(snapshot()).toMatchObject({ theme: "light", dark: false });
    expect(localStorage.getItem(THEME_STORAGE_KEY)).toBeNull();

    reset(true, null);
    runInline();
    expect(snapshot()).toMatchObject({ theme: "dark", dark: true });
    expect(localStorage.getItem(THEME_STORAGE_KEY)).toBeNull();
  });

  it.each([true, false])(
    "matches theme.ts when storage throws (prefersDark %s)",
    (prefersDark) => {
      reset(prefersDark, null);
      const getItem = vi
        .spyOn(Storage.prototype, "getItem")
        .mockImplementation(() => {
          throw new Error("blocked");
        });
      runInline();
      const fromScript = snapshot();

      reset(prefersDark, null);
      applyMode(readMode());
      getItem.mockRestore();
      expect(fromScript).toEqual(snapshot());
    },
  );
});
