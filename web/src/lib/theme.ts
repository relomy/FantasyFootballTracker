// Theme mode and dark palette handling shared by ThemeToggle and tests. index.html
// carries a tiny inline copy of readMode/readPalette/resolveMode/applyMode so the
// theme is set before first paint; keep the two in sync (see docs/design-system.md).

export type ThemeMode = "light" | "dark" | "system";
export type ResolvedTheme = "light" | "dark";
/** Which dark palette applies when the resolved theme is dark. Forest is the default. */
export type DarkPalette = "forest" | "mocha";

export const THEME_STORAGE_KEY = "fft-theme";
export const PALETTE_STORAGE_KEY = "fft-dark-palette";
const DEFAULT_MODE: ThemeMode = "system";
const DEFAULT_PALETTE: DarkPalette = "forest";
/** Class on <html> for a palette; Forest is plain `.dark`, so it has none. */
const MOCHA_CLASS = "theme-mocha";
// Browser-chrome colours: the --background token of each theme and palette (see
// tokens.css). index.html carries the same values in its bootstrap script.
/* oxlint-disable local/no-raw-colour -- the one place palette values live; browser chrome cannot read CSS tokens */
export const THEME_COLORS: Record<ResolvedTheme | "mocha", string> = {
  light: "#f3f5ef",
  dark: "#0b100d",
  mocha: "#1e1e2e",
};
/* oxlint-enable local/no-raw-colour */
const DARK_QUERY = "(prefers-color-scheme: dark)";

export function isThemeMode(value: unknown): value is ThemeMode {
  return value === "light" || value === "dark" || value === "system";
}

export function isDarkPalette(value: unknown): value is DarkPalette {
  return value === "forest" || value === "mocha";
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

export function readPalette(): DarkPalette {
  try {
    const saved = localStorage.getItem(PALETTE_STORAGE_KEY);
    return isDarkPalette(saved) ? saved : DEFAULT_PALETTE;
  } catch {
    return DEFAULT_PALETTE;
  }
}

export function writePalette(palette: DarkPalette): void {
  try {
    localStorage.setItem(PALETTE_STORAGE_KEY, palette);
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

/** Which browser-chrome colour (and palette class) a resolved theme shows: Mocha only ever over dark. */
function paletteKey(
  resolved: ResolvedTheme,
  palette: DarkPalette,
): keyof typeof THEME_COLORS {
  return resolved === "dark" && palette === "mocha" ? "mocha" : resolved;
}

/** Applies the resolved theme; the palette matters only when that is dark. */
export function applyMode(mode: ThemeMode, palette: DarkPalette): void {
  const resolved = resolveMode(mode);
  const key = paletteKey(resolved, palette);
  const root = document.documentElement;
  root.dataset.theme = resolved;
  root.classList.toggle("dark", resolved === "dark");
  root.classList.toggle(MOCHA_CLASS, key === "mocha");
  root.style.colorScheme = resolved;
  document
    .querySelector('meta[name="theme-color"]')
    ?.setAttribute("content", THEME_COLORS[key]);
}

/** Re-applies the theme when the OS preference changes while in system mode. */
export function watchSystemTheme(getMode: () => ThemeMode): () => void {
  const mql = window.matchMedia?.(DARK_QUERY);
  if (!mql) return () => {};
  const onChange = () => {
    if (getMode() === "system") applyMode("system", readPalette());
  };
  mql.addEventListener("change", onChange);
  return () => mql.removeEventListener("change", onChange);
}
