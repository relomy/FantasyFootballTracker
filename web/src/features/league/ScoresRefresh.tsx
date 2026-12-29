import { Button } from "@/components/ui/button";
import { ReadFailed } from "./ReadFailed";

const time = new Intl.DateTimeFormat(undefined, {
  hour: "numeric",
  minute: "2-digit",
});

/** When the scores on screen were read, Refresh, and a refresh that failed. */
export function ScoresRefresh({
  week = null,
  updatedAt,
  isFetching,
  failed,
  onRefresh,
}: {
  week?: number | null;
  updatedAt: number;
  isFetching: boolean;
  failed: boolean;
  onRefresh: () => void;
}) {
  return (
    <>
      {failed && (
        <ReadFailed
          message="Couldn't refresh the scores."
          onRetry={onRefresh}
        />
      )}
      <div className="flex items-center justify-between gap-3 py-3">
        <p className="text-[0.8125rem] text-muted-foreground">
          {week !== null && `Week ${week} · `}Scores from{" "}
          {time.format(updatedAt)}
        </p>
        <Button
          variant="secondary"
          className="h-9 rounded-full px-4 text-[0.875rem] font-semibold"
          disabled={isFetching}
          onClick={onRefresh}
        >
          {isFetching ? "Refreshing…" : "Refresh"}
        </Button>
      </div>
    </>
  );
}
