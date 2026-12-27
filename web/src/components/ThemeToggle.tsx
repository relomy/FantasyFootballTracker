import { useEffect, useId, useRef, useState, type ReactNode } from "react";
import { Sun, Moon, Monitor, SunMoon } from "lucide-react";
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
  { value: "light", label: "Light", icon: <Sun className="size-4" /> },
  { value: "dark", label: "Dark", icon: <Moon className="size-4" /> },
  { value: "system", label: "System", icon: <Monitor className="size-4" /> },
];

/** The Light / Dark / System buttons, the chosen one pressed. */
function Choices({
  value,
  onPick,
}: {
  value: ThemeMode;
  onPick: (value: ThemeMode) => void;
}) {
  return (
    <div role="group" aria-label="Theme" className="flex flex-col">
      {MODES.map((o) => (
        <button
          key={o.value}
          type="button"
          aria-pressed={value === o.value}
          onClick={() => {
            onPick(o.value);
          }}
          className={cn(
            "flex h-11 items-center gap-2.5 rounded-md px-3 text-sm font-medium",
            value === o.value
              ? "bg-primary text-primary-foreground"
              : "text-muted-foreground hover:text-foreground",
          )}
        >
          {o.icon}
          {o.label}
        </button>
      ))}
    </div>
  );
}

/**
 * The theme menu: one icon button. More than one copy can be mounted, so none holds the
 * mode as its own truth: the stored pick is read again on opening and on an OS change.
 */
export default function ThemeToggle({ className }: { className?: string }) {
  const [mode, setMode] = useState<ThemeMode>(readMode);
  const [open, setOpen] = useState(false);
  const panelId = useId();
  const rootRef = useRef<HTMLDivElement>(null);
  const buttonRef = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    applyMode(readMode());
    return watchSystemTheme(readMode);
  }, []);

  useEffect(() => {
    if (!open) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key === "Escape") {
        e.preventDefault();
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

  // Closing after a pick hides the focused button, so hand focus back to the button.
  const closeAfterPick = () => {
    setOpen(false);
    buttonRef.current?.focus();
  };

  return (
    <div
      ref={rootRef}
      className={cn("relative", className)}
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
        aria-label="Theme"
        aria-expanded={open}
        aria-controls={panelId}
        title="Theme"
        onClick={() => {
          setMode(readMode());
          setOpen((o) => !o);
        }}
        className="flex size-11 items-center justify-center rounded-full text-muted-foreground hover:text-foreground"
      >
        <SunMoon aria-hidden="true" className="size-5" />
      </button>
      <div
        id={panelId}
        className={cn(
          "absolute right-0 top-full z-30 mt-1 w-40 rounded-lg border border-border bg-popover p-1.5 text-popover-foreground shadow-md",
          !open && "hidden",
        )}
      >
        <Choices
          value={mode}
          onPick={(next) => {
            writeMode(next);
            setMode(next);
            applyMode(next);
            closeAfterPick();
          }}
        />
      </div>
    </div>
  );
}
