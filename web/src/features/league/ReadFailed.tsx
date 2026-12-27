import { Button } from "@/components/ui/button";

export function ReadFailed({
  message,
  onRetry,
}: {
  message: string;
  onRetry: () => void;
}) {
  return (
    <div
      role="alert"
      className="mt-4 rounded-2xl border border-dashed border-unchecked p-4"
    >
      <p className="text-[0.9375rem] text-muted-foreground">{message}</p>
      <Button
        variant="secondary"
        className="mt-3 h-11 rounded-full px-4 text-[0.9375rem] font-semibold"
        onClick={onRetry}
      >
        Try again
      </Button>
    </div>
  );
}
