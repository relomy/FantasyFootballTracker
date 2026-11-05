import { useEffect, useRef, useState, type ReactNode } from "react";
import { Sun, Moon, Monitor } from "lucide-react";
import { cn } from "@/lib/utils";
import {
  applyMode,
  readMode,
  watchSystemTheme,
  writeMode,
  type ThemeMode,
} from "@/lib/theme";

const OPTIONS: { mode: ThemeMode; label: string; icon: ReactNode }[] = [
  { mode: "light", label: "Light", icon: <Sun className="size-3.5" /> },
  { mode: "system", label: "System", icon: <Monitor className="size-3.5" /> },
  { mode: "dark", label: "Dark", icon: <Moon className="size-3.5" /> },
];

/** Light / System / Dark segmented control; icon-only on mobile, labelled from md. */
export default function ThemeToggle() {
  const [mode, setMode] = useState<ThemeMode>(readMode);
  const modeRef = useRef(mode);

  useEffect(() => {
    modeRef.current = mode;
    applyMode(mode);
  }, [mode]);

  useEffect(() => watchSystemTheme(() => modeRef.current), []);

  return (
    <div
      role="radiogroup"
      aria-label="Theme"
      className="inline-flex rounded-lg bg-muted p-0.5 md:flex"
    >
      {OPTIONS.map((o) => (
        <button
          key={o.mode}
          type="button"
          role="radio"
          aria-checked={mode === o.mode}
          aria-label={o.label}
          title={o.label}
          onClick={() => {
            writeMode(o.mode);
            setMode(o.mode);
          }}
          className={cn(
            "inline-flex h-11 w-11 items-center justify-center gap-1.5 rounded-md text-xs font-medium md:h-7 md:w-auto md:flex-1 md:px-2",
            "focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring",
            mode === o.mode
              ? "bg-card text-primary shadow-sm"
              : "text-muted-foreground hover:text-foreground",
          )}
        >
          {o.icon}
          <span className="hidden md:inline">{o.label}</span>
        </button>
      ))}
    </div>
  );
}
