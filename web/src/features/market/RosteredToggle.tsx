import { useState, type ReactNode } from "react";
import { ChevronDown } from "lucide-react";

/**
 * The players rostered in `scope`, tucked away under a toggle that starts collapsed on every
 * visit. Renders nothing when there are none.
 */
export function RosteredToggle({
  scope,
  count,
  children,
}: {
  scope: string;
  count: number;
  children: ReactNode;
}) {
  const [open, setOpen] = useState(false);
  if (count === 0) return null;
  return (
    <div className="mt-4">
      <button
        type="button"
        onClick={() => setOpen((o) => !o)}
        aria-expanded={open}
        className="flex items-center gap-2 text-sm text-muted-foreground"
      >
        <ChevronDown
          size={16}
          className={`transition-transform ${open ? "" : "-rotate-90"}`}
        />
        Rostered in {scope} ({count})
      </button>
      {open && children}
    </div>
  );
}
