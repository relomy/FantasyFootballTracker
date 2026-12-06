import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
  PALETTE_STORAGE_KEY,
  THEME_COLORS,
  THEME_STORAGE_KEY,
  applyMode,
  readMode,
  readPalette,
  writePalette,
  resolveMode,
  watchSystemTheme,
} from "./theme";

function stubMatchMedia(prefersDark: boolean) {
  const listeners = new Set<() => void>();
  const mql = {
    matches: prefersDark,
    addEventListener: (_: string, cb: () => void) => listeners.add(cb),
    removeEventListener: (_: string, cb: () => void) => listeners.delete(cb),
  };
  vi.stubGlobal("matchMedia", vi.fn().mockReturnValue(mql));
  return {
    listeners,
    flip(next: boolean) {
      mql.matches = next;
      listeners.forEach((cb) => cb());
    },
  };
}

const html = () => document.documentElement;
const chrome = () =>
  document.querySelector('meta[name="theme-color"]')?.getAttribute("content");

describe("theme", () => {
  beforeEach(() => {
    localStorage.clear();
    document.documentElement.classList.remove("dark", "theme-mocha");
    delete document.documentElement.dataset.theme;
    document.head.innerHTML = '<meta name="theme-color" content="#000000" />';
    stubMatchMedia(false);
  });
  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  describe("readMode", () => {
    it("defaults to system when nothing is stored", () => {
      expect(readMode()).toBe("system");
    });

    it.each(["light", "dark", "system"] as const)("returns stored %s", (m) => {
      localStorage.setItem(THEME_STORAGE_KEY, m);
      expect(readMode()).toBe(m);
    });

    it("falls back to system for an invalid stored value", () => {
      localStorage.setItem(THEME_STORAGE_KEY, "purple");
      expect(readMode()).toBe("system");
    });

    it("falls back to system when storage is unavailable", () => {
      vi.spyOn(Storage.prototype, "getItem").mockImplementation(() => {
        throw new Error("blocked");
      });
      expect(readMode()).toBe("system");
    });
  });

  describe("resolveMode", () => {
    it("passes explicit modes through", () => {
      expect(resolveMode("light")).toBe("light");
      expect(resolveMode("dark")).toBe("dark");
    });

    it("follows the system preference in system mode", () => {
      stubMatchMedia(true);
      expect(resolveMode("system")).toBe("dark");
      stubMatchMedia(false);
      expect(resolveMode("system")).toBe("light");
    });
  });

  describe("applyMode", () => {
    it("sets data-theme, the dark class and color-scheme", () => {
      applyMode("dark", "forest");
      const root = document.documentElement;
      expect(root.dataset.theme).toBe("dark");
      expect(root.classList.contains("dark")).toBe(true);
      expect(root.style.colorScheme).toBe("dark");

      applyMode("light", "forest");
      expect(root.dataset.theme).toBe("light");
      expect(root.classList.contains("dark")).toBe(false);
      expect(root.style.colorScheme).toBe("light");
    });
  });

  describe("watchSystemTheme", () => {
    it("re-applies when the system preference changes in system mode", () => {
      const media = stubMatchMedia(false);
      const stop = watchSystemTheme(() => "system");
      media.flip(true);
      expect(document.documentElement.dataset.theme).toBe("dark");
      media.flip(false);
      expect(document.documentElement.dataset.theme).toBe("light");
      stop();
      expect(media.listeners.size).toBe(0);
    });

    it("ignores system changes while a fixed mode is chosen", () => {
      const media = stubMatchMedia(false);
      applyMode("light", "forest");
      watchSystemTheme(() => "light");
      media.flip(true);
      expect(document.documentElement.dataset.theme).toBe("light");
    });
  });

  describe("dark palette", () => {
    it("defaults to forest when nothing is stored", () => {
      expect(readPalette()).toBe("forest");
    });

    it("persists the chosen palette under its own storage key", () => {
      writePalette("mocha");
      expect(localStorage.getItem(PALETTE_STORAGE_KEY)).toBe("mocha");
      expect(PALETTE_STORAGE_KEY).not.toBe(THEME_STORAGE_KEY);
      expect(readPalette()).toBe("mocha");
    });

    it("falls back to forest for an invalid stored value", () => {
      localStorage.setItem(PALETTE_STORAGE_KEY, "solarized");
      expect(readPalette()).toBe("forest");
    });

    it("falls back to forest when storage is unavailable", () => {
      vi.spyOn(Storage.prototype, "getItem").mockImplementation(() => {
        throw new Error("blocked");
      });
      expect(readPalette()).toBe("forest");
    });

    it("dark + mocha sets both the dark and theme-mocha classes", () => {
      applyMode("dark", "mocha");
      expect(html().classList.contains("dark")).toBe(true);
      expect(html().classList.contains("theme-mocha")).toBe(true);
      expect(chrome()).toBe(THEME_COLORS.mocha);
    });

    it("dark + forest sets only the dark class", () => {
      applyMode("dark", "forest");
      expect(html().classList.contains("dark")).toBe(true);
      expect(html().classList.contains("theme-mocha")).toBe(false);
      expect(chrome()).toBe(THEME_COLORS.dark);
    });

    it("light ignores the palette and clears a previous palette class", () => {
      applyMode("dark", "mocha");
      applyMode("light", "mocha");
      expect(html().classList.contains("dark")).toBe(false);
      expect(html().classList.contains("theme-mocha")).toBe(false);
      expect(chrome()).toBe(THEME_COLORS.light);
    });

    it("system + OS dark uses the palette", () => {
      stubMatchMedia(true);
      applyMode("system", "mocha");
      expect(html().classList.contains("dark")).toBe(true);
      expect(html().classList.contains("theme-mocha")).toBe(true);
    });

    it("system + OS light ignores the palette", () => {
      stubMatchMedia(false);
      applyMode("system", "mocha");
      expect(html().classList.contains("theme-mocha")).toBe(false);
    });

    it("a system change to dark picks up the stored palette", () => {
      writePalette("mocha");
      const media = stubMatchMedia(false);
      watchSystemTheme(() => "system");
      media.flip(true);
      expect(html().classList.contains("theme-mocha")).toBe(true);
    });
  });
});
