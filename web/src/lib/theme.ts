// Theme mode handling shared by ThemeToggle and tests. index.html carries a
// tiny inline copy of readMode/resolveMode/applyMode so the theme is set before
// first paint; keep the two in sync (see docs/design-system.md).

export type ThemeMode = "light" | "dark" | "system";
export type ResolvedTheme = "light" | "dark";

export const THEME_STORAGE_KEY = "fft-theme";
const DEFAULT_MODE: ThemeMode = "system";
// Browser-chrome colours: the --background token of each theme (see tokens.css).
// index.html carries the same two values in its bootstrap script.
export const THEME_COLORS: Record<ResolvedTheme, string> = {
  // eslint-disable-next-line local/no-raw-colour -- the one place palette values live; browser chrome cannot read CSS tokens
  light: "#f3f5ef",
  // eslint-disable-next-line local/no-raw-colour -- the one place palette values live; browser chrome cannot read CSS tokens
  dark: "#0b100d",
};
const DARK_QUERY = "(prefers-color-scheme: dark)";

export function isThemeMode(value: unknown): value is ThemeMode {
  return value === "light" || value === "dark" || value === "system";
}

export function readMode(): ThemeMode {
  try {
    const saved = localStorage.getItem(THEME_STORAGE_KEY);
    return isThemeMode(saved) ? saved : DEFAULT_MODE;
  } catch {
    return DEFAULT_MODE;
  }
}

export function writeMode(mode: ThemeMode): void {
  try {
    localStorage.setItem(THEME_STORAGE_KEY, mode);
  } catch {
    // Storage unavailable: the choice just won't persist.
  }
}

function systemPrefersDark(): boolean {
  return window.matchMedia?.(DARK_QUERY).matches ?? false;
}

export function resolveMode(mode: ThemeMode): ResolvedTheme {
  if (mode !== "system") return mode;
  return systemPrefersDark() ? "dark" : "light";
}

export function applyMode(mode: ThemeMode): void {
  const resolved = resolveMode(mode);
  const root = document.documentElement;
  root.dataset.theme = resolved;
  root.classList.toggle("dark", resolved === "dark");
  root.style.colorScheme = resolved;
  document
    .querySelector('meta[name="theme-color"]')
    ?.setAttribute("content", THEME_COLORS[resolved]);
}

/** Re-applies the theme when the OS preference changes while in system mode. */
export function watchSystemTheme(getMode: () => ThemeMode): () => void {
  const mql = window.matchMedia?.(DARK_QUERY);
  if (!mql) return () => {};
  const onChange = () => {
    if (getMode() === "system") applyMode("system");
  };
  mql.addEventListener("change", onChange);
  return () => mql.removeEventListener("change", onChange);
}
