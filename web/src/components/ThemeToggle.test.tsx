import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import ThemeToggle from "./ThemeToggle";

const STORAGE_KEY = "fft-theme";
const PALETTE_KEY = "fft-dark-palette";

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
  vi.stubGlobal("matchMedia", vi.fn().mockReturnValue(mql));
}

const hasMocha = () =>
  document.documentElement.classList.contains("theme-mocha");

describe("ThemeToggle", () => {
  beforeEach(() => {
    localStorage.clear();
    document.documentElement.classList.remove("dark", "theme-mocha");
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

    const group = screen.getByRole("radiogroup", { name: "Theme" });
    for (const r of within(group).getAllByRole("radio")) {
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

  describe("dark palette picker", () => {
    it("offers Forest and Mocha in a labelled group with Forest checked by default", () => {
      render(<ThemeToggle />);

      const group = screen.getByRole("radiogroup", { name: "Dark palette" });
      expect(within(group).getAllByRole("radio")).toHaveLength(2);
      expect(screen.getByRole("radio", { name: "Forest" })).toBeChecked();
      expect(screen.getByRole("radio", { name: "Mocha" })).not.toBeChecked();
      expect(localStorage.getItem(PALETTE_KEY)).toBeNull();
    });

    it("persists Mocha and re-applies it at once in dark mode", async () => {
      localStorage.setItem(STORAGE_KEY, "dark");
      const user = userEvent.setup();
      render(<ThemeToggle />);
      expect(hasMocha()).toBe(false);

      await user.click(screen.getByRole("radio", { name: "Mocha" }));

      expect(localStorage.getItem(PALETTE_KEY)).toBe("mocha");
      expect(screen.getByRole("radio", { name: "Mocha" })).toBeChecked();
      expect(document.documentElement.classList.contains("dark")).toBe(true);
      expect(hasMocha()).toBe(true);
    });

    it("restores a stored Mocha palette on mount", () => {
      localStorage.setItem(STORAGE_KEY, "dark");
      localStorage.setItem(PALETTE_KEY, "mocha");

      render(<ThemeToggle />);

      expect(screen.getByRole("radio", { name: "Mocha" })).toBeChecked();
      expect(hasMocha()).toBe(true);
    });

    it("keeps Mocha off in light mode and applies it when dark is chosen", async () => {
      localStorage.setItem(STORAGE_KEY, "light");
      localStorage.setItem(PALETTE_KEY, "mocha");
      const user = userEvent.setup();
      render(<ThemeToggle />);
      expect(hasMocha()).toBe(false);

      await user.click(screen.getByRole("radio", { name: "Dark" }));

      expect(hasMocha()).toBe(true);
    });

    it("uses the palette in system mode when the OS is dark", () => {
      mockMatchMedia(true);
      localStorage.setItem(PALETTE_KEY, "mocha");

      render(<ThemeToggle />);

      expect(hasMocha()).toBe(true);
    });

    it("treats an invalid stored palette as Forest", () => {
      localStorage.setItem(STORAGE_KEY, "dark");
      localStorage.setItem(PALETTE_KEY, "bogus");

      render(<ThemeToggle />);

      expect(screen.getByRole("radio", { name: "Forest" })).toBeChecked();
      expect(hasMocha()).toBe(false);
    });

    it("switches back to Forest and clears the palette class", async () => {
      localStorage.setItem(STORAGE_KEY, "dark");
      localStorage.setItem(PALETTE_KEY, "mocha");
      const user = userEvent.setup();
      render(<ThemeToggle />);

      await user.click(screen.getByRole("radio", { name: "Forest" }));

      expect(localStorage.getItem(PALETTE_KEY)).toBe("forest");
      expect(hasMocha()).toBe(false);
    });

    it("gives every option a 44px mobile hit area and no clipping", () => {
      render(<ThemeToggle />);

      for (const name of ["Forest", "Mocha"]) {
        const radio = screen.getByRole("radio", { name });
        expect(radio).toHaveClass("h-11", "min-w-11");
        expect(radio.className).not.toMatch(/truncate|overflow-/);
      }
    });
  });
});

describe("ThemeToggle settings button (phone)", () => {
  beforeEach(() => {
    localStorage.clear();
    mockMatchMedia(false);
  });

  it("collapses the controls behind one settings button until opened", async () => {
    const user = userEvent.setup();
    render(<ThemeToggle />);
    const button = screen.getByRole("button", { name: "Theme settings" });
    const panel = document.getElementById(
      button.getAttribute("aria-controls") ?? "",
    );

    expect(button).toHaveAttribute("aria-expanded", "false");
    expect(panel).toHaveClass("hidden");
    // The floating panel uses the popover token role (docs/design-system.md).
    expect(panel).toHaveClass("bg-popover");

    await user.click(button);

    expect(button).toHaveAttribute("aria-expanded", "true");
    expect(panel).not.toHaveClass("hidden");

    await user.keyboard("{Escape}");

    expect(button).toHaveAttribute("aria-expanded", "false");
  });

  it("closes when a pointer lands outside the panel, but not inside it", async () => {
    const user = userEvent.setup();
    render(
      <div>
        <ThemeToggle />
        <p>elsewhere</p>
      </div>,
    );
    const button = screen.getByRole("button", { name: "Theme settings" });

    await user.click(button);
    await user.click(screen.getByRole("radiogroup", { name: "Theme" }));
    expect(button).toHaveAttribute("aria-expanded", "true");

    await user.click(screen.getByText("elsewhere"));
    expect(button).toHaveAttribute("aria-expanded", "false");
  });

  it("closes after a theme or palette is picked", async () => {
    const user = userEvent.setup();
    render(<ThemeToggle />);
    const button = screen.getByRole("button", { name: "Theme settings" });

    await user.click(button);
    await user.click(screen.getByRole("radio", { name: "Dark" }));
    expect(button).toHaveAttribute("aria-expanded", "false");

    await user.click(button);
    await user.click(screen.getByRole("radio", { name: "Mocha" }));
    expect(button).toHaveAttribute("aria-expanded", "false");
  });

  it("returns focus to the settings button when Escape closes the panel", async () => {
    const user = userEvent.setup();
    render(<ThemeToggle />);
    const button = screen.getByRole("button", { name: "Theme settings" });

    await user.click(button);
    screen.getByRole("radio", { name: "Dark" }).focus();
    await user.keyboard("{Escape}");

    expect(button).toHaveAttribute("aria-expanded", "false");
    expect(button).toHaveFocus();
  });

  it("returns focus to the settings button when a pick closes the panel", async () => {
    const user = userEvent.setup();
    render(<ThemeToggle />);
    const button = screen.getByRole("button", { name: "Theme settings" });

    await user.click(button);
    screen.getByRole("radio", { name: "Dark" }).focus();
    await user.keyboard("{Enter}");
    expect(button).toHaveAttribute("aria-expanded", "false");
    expect(button).toHaveFocus();

    await user.click(button);
    screen.getByRole("radio", { name: "Mocha" }).focus();
    await user.keyboard("{Enter}");
    expect(button).toHaveFocus();
  });

  it("closes when keyboard focus moves out of the panel", async () => {
    const user = userEvent.setup();
    render(
      <div>
        <ThemeToggle />
        <a href="#next">next</a>
      </div>,
    );
    const button = screen.getByRole("button", { name: "Theme settings" });

    await user.click(button);
    screen.getByRole("radio", { name: "Mocha" }).focus();
    await user.tab();

    expect(screen.getByRole("link", { name: "next" })).toHaveFocus();
    expect(button).toHaveAttribute("aria-expanded", "false");
  });
});
