import { useEffect, useState } from "react";
import { Sun, Moon, Monitor } from "lucide-react";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { Label } from "@/components/ui/label";
import { Separator } from "@/components/ui/separator";

type Mode = "light" | "dark" | "system";
const STORAGE_KEY = "fft-theme";

export default function ThemeToggle() {
  const [mode, setMode] = useState<Mode>(() => {
    const saved =
      (localStorage.getItem(STORAGE_KEY) as Mode | null) ?? "system";
    return saved;
  });

  useEffect(() => {
    localStorage.setItem(STORAGE_KEY, mode);
    applyMode(mode);
  }, [mode]);

  useEffect(() => {
    // apply once on mount in case of SSR/first paint
    applyMode(mode);
  }, []);

  return (
    <div className="flex items-center gap-2">
      <Label htmlFor="theme" className="text-xs opacity-70">
        Theme
      </Label>
      <Select value={mode} onValueChange={(v: Mode) => setMode(v)}>
        <SelectTrigger id="theme" className="w-[160px]">
          <SelectValue placeholder="Select theme" />
        </SelectTrigger>
        <SelectContent>
          <SelectItem value="light">
            <span className="inline-flex items-center gap-2">
              <Sun className="h-4 w-4" /> Light
            </span>
          </SelectItem>
          <SelectItem value="dark">
            <span className="inline-flex items-center gap-2">
              <Moon className="h-4 w-4" /> Dark
            </span>
          </SelectItem>
          <SelectItem value="system">
            <span className="inline-flex items-center gap-2">
              <Monitor className="h-4 w-4" /> System
            </span>
          </SelectItem>
        </SelectContent>
      </Select>
      <Separator orientation="vertical" className="mx-1 h-6" />
    </div>
  );
}

function applyMode(mode: Mode) {
  const root = document.documentElement;
  const prefersDark =
    window.matchMedia?.("(prefers-color-scheme: dark)").matches ?? false;

  // Tailwind v4: manage color-scheme via data attribute on <html>
  const resolved = mode === "system" ? (prefersDark ? "dark" : "light") : mode;
  root.dataset.theme = resolved; // optional, for your own selectors
  if (resolved === "dark") {
    root.classList.add("dark");
  } else {
    root.classList.remove("dark");
  }
}
