import { useEffect, useRef, useState, type ReactNode } from "react";
import { Sun, Moon, Monitor } from "lucide-react";
import { cn } from "@/lib/utils";
import {
  applyMode,
  readMode,
  readPalette,
  watchSystemTheme,
  writeMode,
  writePalette,
  type DarkPalette,
  type ThemeMode,
} from "@/lib/theme";

interface Option<T extends string> {
  value: T;
  label: string;
  icon?: ReactNode;
}

const MODES: Option<ThemeMode>[] = [
  { value: "light", label: "Light", icon: <Sun className="size-3.5" /> },
  { value: "system", label: "System", icon: <Monitor className="size-3.5" /> },
  { value: "dark", label: "Dark", icon: <Moon className="size-3.5" /> },
];

const PALETTES: Option<DarkPalette>[] = [
  { value: "forest", label: "Forest" },
  { value: "mocha", label: "Mocha" },
];

interface SegmentsProps<T extends string> {
  label: string;
  options: Option<T>[];
  value: T;
  onPick: (value: T) => void;
  /** Icon-only on mobile, labelled from md (Theme); false keeps the label always visible. */
  iconOnlyOnMobile: boolean;
}

/** A labelled single-choice segmented control; 44px touch targets on mobile. */
function Segments<T extends string>({
  label,
  options,
  value,
  onPick,
  iconOnlyOnMobile,
}: SegmentsProps<T>) {
  const sizing = iconOnlyOnMobile ? "w-11 md:w-auto" : "min-w-11 px-3";
  const labelClass = iconOnlyOnMobile ? "hidden md:inline" : undefined;
  return (
    <div
      role="radiogroup"
      aria-label={label}
      className="inline-flex rounded-lg bg-muted p-0.5 md:flex"
    >
      {options.map((o) => (
        <button
          key={o.value}
          type="button"
          role="radio"
          aria-checked={value === o.value}
          aria-label={o.label}
          title={o.label}
          onClick={() => {
            onPick(o.value);
          }}
          className={cn(
            "inline-flex h-11 items-center justify-center gap-1.5 rounded-md text-xs font-medium md:h-7 md:flex-1 md:px-2",
            sizing,
            "focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring",
            value === o.value
              ? "bg-card text-primary shadow-sm"
              : "text-muted-foreground hover:text-foreground",
          )}
        >
          {o.icon}
          <span className={labelClass}>{o.label}</span>
        </button>
      ))}
    </div>
  );
}

/**
 * Light / System / Dark control plus the dark palette (Forest / Mocha), which applies
 * whenever the resolved theme is dark.
 */
export default function ThemeToggle() {
  const [mode, setMode] = useState<ThemeMode>(readMode);
  const [palette, setPalette] = useState<DarkPalette>(readPalette);
  const modeRef = useRef(mode);

  useEffect(() => {
    modeRef.current = mode;
    applyMode(mode, palette);
  }, [mode, palette]);

  useEffect(() => watchSystemTheme(() => modeRef.current), []);

  return (
    <div className="flex flex-col items-end gap-1.5 md:items-stretch">
      <Segments
        label="Theme"
        options={MODES}
        value={mode}
        iconOnlyOnMobile
        onPick={(next) => {
          writeMode(next);
          setMode(next);
        }}
      />
      <p className="hidden px-1 text-[11px] font-semibold uppercase tracking-[0.08em] text-muted-foreground md:block">
        Dark palette
      </p>
      <Segments
        label="Dark palette"
        options={PALETTES}
        value={palette}
        iconOnlyOnMobile={false}
        onPick={(next) => {
          writePalette(next);
          setPalette(next);
        }}
      />
    </div>
  );
}
