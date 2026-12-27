import { Notice } from "@/components/SignalNotices";
import { compact } from "@/lib/format";
import { PageSection } from "./PageSection";
import { useSleeperWindows, type SleeperWindow } from "./useSleeperWindows";

const COUNT = "block text-[21px] font-bold leading-tight [font-stretch:78%]";
const NOTE =
  "block text-balance py-0.5 text-sm leading-tight [font-stretch:90%] text-muted-foreground";

function Count({ n, verb }: { n: number; verb: "added" | "dropped" }) {
  const added = verb === "added";
  return (
    <b
      className={`${COUNT} ${added ? "text-being-added" : "text-being-dropped"}`}
    >
      <span aria-hidden="true">{`${added ? "+" : "−"}${compact(n)}`}</span>
      <span className="sr-only">{`${compact(n)} ${verb}`}</span>
    </b>
  );
}

function Said({ w }: { w: SleeperWindow }) {
  if (w.state === "pending")
    return (
      <span className="my-1 block h-5 w-12 animate-pulse rounded-md bg-muted">
        <span className="sr-only">Loading</span>
      </span>
    );
  if (w.state === "failed") return <span className={NOTE}>Couldn't load</span>;
  const { added, dropped, missed } = w;
  return (
    <>
      {added !== undefined && <Count n={added} verb="added" />}
      {dropped !== undefined && <Count n={dropped} verb="dropped" />}
      {added === undefined && dropped === undefined && (
        <span className={NOTE}>Not in the top 100</span>
      )}
      {missed.map((list) => (
        <span key={list} className={NOTE}>{`Couldn't load ${list}`}</span>
      ))}
    </>
  );
}

export function SleeperWindows({ playerId }: { playerId: string }) {
  const windows = useSleeperWindows(playerId);
  const stale = new Set(
    windows.flatMap((w) => (w.state === "read" ? w.stale : [])),
  );
  return (
    <PageSection title="Across Sleeper">
      <ul className="grid grid-cols-3 gap-2">
        {windows.map((w) => (
          <li
            key={w.label}
            className="min-w-0 rounded-xl bg-card px-3 py-[11px] lg:border lg:border-border"
          >
            <Said w={w} />
            <span className="block text-[13.5px] text-muted-foreground">
              {w.label}
            </span>
          </li>
        ))}
      </ul>
      {[...stale].map((message) => (
        <Notice key={message} message={message} />
      ))}
    </PageSection>
  );
}
