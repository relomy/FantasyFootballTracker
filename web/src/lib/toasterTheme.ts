export type ToasterTheme = "light" | "dark" | "system";

/** next-themes may report any string (e.g. a custom theme); the toaster understands three. */
export function toToasterTheme(theme: string): ToasterTheme {
  return theme === "light" || theme === "dark" ? theme : "system";
}
