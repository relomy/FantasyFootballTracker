import { useEffect, useState } from "react";

// localStorage key
const KEY = "fft-theme"; // 'light' | 'dark' | 'system'

export function ThemeToggle() {
  const [mode, setMode] = useState<"light" | "dark" | "system">(() => {
    const saved = localStorage.getItem(KEY);
    return (saved as any) || "system";
  });

  useEffect(() => {
    const root = document.documentElement;
    const prefersDark = window.matchMedia(
      "(prefers-color-scheme: dark)"
    ).matches;

    const apply = (m: "light" | "dark" | "system") => {
      const dark = m === "system" ? prefersDark : m === "dark";
      root.classList.toggle("dark", dark);
      localStorage.setItem(KEY, m);
    };

    apply(mode);

    // react to OS theme changes when on 'system'
    if (mode === "system") {
      const mq = window.matchMedia("(prefers-color-scheme: dark)");
      const handler = () => apply("system");
      mq.addEventListener("change", handler);
      return () => mq.removeEventListener("change", handler);
    }
  }, [mode]);

  return (
    <div className="inline-flex items-center gap-2">
      <label className="text-xs opacity-70">Theme</label>
      <select
        value={mode}
        onChange={(e) => setMode(e.target.value as any)}
        className="rounded-md border border-zinc-300 bg-white px-2 py-1 text-sm dark:border-zinc-700 dark:bg-zinc-900"
        aria-label="Theme"
      >
        <option value="light">Light</option>
        <option value="dark">Dark</option>
        <option value="system">System</option>
      </select>
    </div>
  );
}
