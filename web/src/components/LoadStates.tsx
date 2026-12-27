import { CouldntCheck } from "@/components/CouldntCheck";
import { AlertTriangle } from "lucide-react";
import { Skeleton } from "@/components/ui/skeleton";

/** Placeholder rows while a Market view loads; `label` is read out to screen readers. */
export function LoadingState({ label }: { label: string }) {
  return (
    <div role="status" aria-live="polite" className="mt-6 space-y-2">
      <span className="sr-only">{label}</span>
      {[0, 1, 2, 3].map((i) => (
        <Skeleton key={i} className="h-14 w-full rounded-lg" />
      ))}
    </div>
  );
}

export function ErrorState({ message }: { message: string }) {
  return (
    <CouldntCheck
      as="p"
      role="alert"
      className="mt-6 flex items-center gap-2 rounded-md p-4 text-sm"
    >
      <AlertTriangle className="h-4 w-4" />
      {message}
    </CouldntCheck>
  );
}
