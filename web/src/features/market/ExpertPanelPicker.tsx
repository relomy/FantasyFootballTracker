import type { ExpertPanel } from "@/types/dtos";
import { EXPERT_PANELS } from "@/lib/expertPanels";

/** Which one Expert panel's ranks to show; panels are never merged. */
export function ExpertPanelPicker({
  value,
  onChange,
}: {
  value: ExpertPanel;
  onChange: (value: ExpertPanel) => void;
}) {
  return (
    <div role="group" aria-label="Expert panel" className="mt-2.5 mb-2.5 flex">
      {EXPERT_PANELS.map((p) => (
        <button
          key={p.value}
          type="button"
          aria-pressed={p.value === value}
          onClick={() => onChange(p.value)}
          className={`min-h-11 rounded-full px-2.5 text-[14.5px] font-semibold ${
            p.value === value
              ? "bg-secondary text-secondary-foreground"
              : "text-muted-foreground"
          }`}
        >
          {p.label}
        </button>
      ))}
    </div>
  );
}
