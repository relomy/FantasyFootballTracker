import { useEffect, useId, useRef, useState, type ReactNode } from "react";
import { Sun, Moon, Monitor, Settings } from "lucide-react";
import { cn } from "@/lib/utils";
import {
  applyMode,
  readMode,
  watchSystemTheme,
  writeMode,
  type ThemeMode,
} from "@/lib/theme";

interface Option {
  value: ThemeMode;
  label: string;
  icon?: ReactNode;
}

const MODES: Option[] = [
  { value: "light", label: "Light", icon: <Sun className="size-3.5" /> },
  { value: "system", label: "System", icon: <Monitor className="size-3.5" /> },
  { value: "dark", label: "Dark", icon: <Moon className="size-3.5" /> },
];

/** The labelled Light / System / Dark radio group; 44px touch targets on mobile. */
function Segments({
  value,
  onPick,
}: {
  value: ThemeMode;
  onPick: (value: ThemeMode) => void;
}) {
  return (
    <div
      role="radiogroup"
      aria-label="Theme"
      className="inline-flex rounded-lg bg-muted p-0.5 md:flex"
    >
      {MODES.map((o) => (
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
            "inline-flex h-11 w-11 items-center justify-center gap-1.5 rounded-md text-xs font-medium md:h-7 md:w-auto md:flex-1 md:px-2",
            "focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring",
            value === o.value
              ? "bg-primary text-primary-foreground"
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

/** Light / System / Dark control. */
export default function ThemeToggle() {
  const [mode, setMode] = useState<ThemeMode>(readMode);
  const [open, setOpen] = useState(false);
  const panelId = useId();
  const modeRef = useRef(mode);
  const rootRef = useRef<HTMLDivElement>(null);
  const buttonRef = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    modeRef.current = mode;
    applyMode(mode);
  }, [mode]);

  useEffect(() => watchSystemTheme(() => modeRef.current), []);

  useEffect(() => {
    if (!open) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key === "Escape") {
        setOpen(false);
        // The panel is about to be hidden; keep focus from falling back to <body>.
        buttonRef.current?.focus();
      }
    };
    const onPointerDown = (e: PointerEvent) => {
      if (e.target instanceof Node && !rootRef.current?.contains(e.target)) {
        setOpen(false);
      }
    };
    document.addEventListener("keydown", onKey);
    document.addEventListener("pointerdown", onPointerDown);
    return () => {
      document.removeEventListener("keydown", onKey);
      document.removeEventListener("pointerdown", onPointerDown);
    };
  }, [open]);

  // Closing after a pick hides the focused radio, so hand focus back to the button.
  const closeAfterPick = () => {
    setOpen(false);
    buttonRef.current?.focus();
  };

  // On phones the controls sit behind one settings button; from md they are always shown.
  return (
    <div
      ref={rootRef}
      className="relative flex justify-end md:static md:block"
      onBlur={(e) => {
        // Tabbing out of the open panel closes it; a null target is a pointer press, handled above.
        if (
          e.relatedTarget instanceof Node &&
          !e.currentTarget.contains(e.relatedTarget)
        ) {
          setOpen(false);
        }
      }}
    >
      <button
        ref={buttonRef}
        type="button"
        aria-label="Theme settings"
        aria-expanded={open}
        aria-controls={panelId}
        title="Theme settings"
        onClick={() => {
          setOpen((o) => !o);
        }}
        className="inline-flex size-11 items-center justify-center rounded-lg bg-muted text-muted-foreground hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring md:hidden"
      >
        <Settings className="size-4" />
      </button>
      <div
        id={panelId}
        className={cn(
          "absolute right-0 top-full z-20 mt-2 flex-col items-end gap-1.5 rounded-lg border border-border bg-popover p-2 text-popover-foreground shadow-md md:static md:mt-0 md:flex md:items-stretch md:border-0 md:bg-transparent md:p-0 md:shadow-none",
          open ? "flex" : "hidden",
        )}
      >
        <Segments
          value={mode}
          onPick={(next) => {
            writeMode(next);
            setMode(next);
            closeAfterPick();
          }}
        />
      </div>
    </div>
  );
}
