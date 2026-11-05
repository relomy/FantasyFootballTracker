import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import ThemeToggle from "./ThemeToggle";

const STORAGE_KEY = "fft-theme";

// Installs a controllable window.matchMedia stub. `prefersDark` decides what the
// "(prefers-color-scheme: dark)" query reports.
function mockMatchMedia(prefersDark: boolean) {
  const mql = {
    matches: prefersDark,
    media: "(prefers-color-scheme: dark)",
    onchange: null,
    addListener: vi.fn(),
    removeListener: vi.fn(),
    addEventListener: vi.fn(),
    removeEventListener: vi.fn(),
    dispatchEvent: vi.fn(),
  };
  vi.stubGlobal(
    "matchMedia",
    vi.fn().mockReturnValue(mql as unknown as MediaQueryList),
  );
}

describe("ThemeToggle", () => {
  beforeEach(() => {
    localStorage.clear();
    document.documentElement.classList.remove("dark");
    delete document.documentElement.dataset.theme;
    mockMatchMedia(false);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it("restores a saved dark mode from localStorage and applies it on mount", () => {
    localStorage.setItem(STORAGE_KEY, "dark");

    render(<ThemeToggle />);

    expect(document.documentElement.dataset.theme).toBe("dark");
    expect(document.documentElement.classList.contains("dark")).toBe(true);
  });

  it("restores a saved light mode and clears the dark class on mount", () => {
    localStorage.setItem(STORAGE_KEY, "light");

    render(<ThemeToggle />);

    expect(document.documentElement.dataset.theme).toBe("light");
    expect(document.documentElement.classList.contains("dark")).toBe(false);
  });

  it("resolves system mode against matchMedia (prefers dark -> dark)", () => {
    localStorage.setItem(STORAGE_KEY, "system");
    mockMatchMedia(true);

    render(<ThemeToggle />);

    expect(document.documentElement.dataset.theme).toBe("dark");
    expect(document.documentElement.classList.contains("dark")).toBe(true);
  });

  it("resolves system mode against matchMedia (prefers light -> light)", () => {
    localStorage.setItem(STORAGE_KEY, "system");
    mockMatchMedia(false);

    render(<ThemeToggle />);

    expect(document.documentElement.dataset.theme).toBe("light");
    expect(document.documentElement.classList.contains("dark")).toBe(false);
  });

  it("persists and re-applies the new mode when a segment is chosen", async () => {
    localStorage.setItem(STORAGE_KEY, "light");
    const user = userEvent.setup();

    render(<ThemeToggle />);
    expect(document.documentElement.classList.contains("dark")).toBe(false);

    await user.click(screen.getByRole("radio", { name: "Dark" }));

    expect(localStorage.getItem(STORAGE_KEY)).toBe("dark");
    expect(document.documentElement.dataset.theme).toBe("dark");
    expect(document.documentElement.classList.contains("dark")).toBe(true);
  });

  it("follows live system preference changes while in system mode", () => {
    localStorage.setItem(STORAGE_KEY, "system");
    let handler: (() => void) | undefined;
    const mql = {
      matches: false,
      addEventListener: (_: string, cb: () => void) => (handler = cb),
      removeEventListener: vi.fn(),
    };
    vi.stubGlobal("matchMedia", vi.fn().mockReturnValue(mql));

    render(<ThemeToggle />);
    expect(document.documentElement.dataset.theme).toBe("light");

    mql.matches = true;
    act(() => handler?.());
    expect(document.documentElement.dataset.theme).toBe("dark");
  });

  it("treats an invalid stored value as System", () => {
    localStorage.setItem(STORAGE_KEY, "bogus");

    render(<ThemeToggle />);

    expect(document.documentElement.dataset.theme).toBe("light");
    expect(screen.getByRole("radio", { name: "System" })).toBeChecked();
  });

  it.each([
    [false, "light"],
    [true, "dark"],
  ])(
    "with nothing stored follows the OS (prefersDark %s -> %s) and writes nothing",
    (prefersDark, expected) => {
      mockMatchMedia(prefersDark);

      render(<ThemeToggle />);

      expect(document.documentElement.dataset.theme).toBe(expected);
      expect(screen.getByRole("radio", { name: "System" })).toBeChecked();
      expect(localStorage.getItem(STORAGE_KEY)).toBeNull();
    },
  );

  it("gives every option a 44px mobile hit area", () => {
    render(<ThemeToggle />);

    for (const r of screen.getAllByRole("radio")) {
      expect(r).toHaveClass("h-11", "w-11");
    }
  });

  it("persists System only once the user explicitly picks it", async () => {
    const user = userEvent.setup();

    render(<ThemeToggle />);
    expect(localStorage.getItem(STORAGE_KEY)).toBeNull();

    await user.click(screen.getByRole("radio", { name: "System" }));

    expect(localStorage.getItem(STORAGE_KEY)).toBe("system");
  });

  it("offers Light, System and Dark in a labelled group with one checked", () => {
    localStorage.setItem(STORAGE_KEY, "system");

    render(<ThemeToggle />);

    const group = screen.getByRole("radiogroup", { name: "Theme" });
    expect(within(group).getAllByRole("radio")).toHaveLength(3);
    expect(screen.getByRole("radio", { name: "System" })).toBeChecked();
    expect(screen.getByRole("radio", { name: "Light" })).not.toBeChecked();
  });
});
