import { CouldntCheck } from "@/components/CouldntCheck";
// What Waiver ranks says when there are none, or they are old or partly missing.
import { useWaiverRanks } from "@/queries/waiverRanks";
import type {
  ExpertPanel,
  ReadyWaiverRanks,
  WaiverRanking,
  WaiverRanks,
} from "@/types/dtos";
import { otherPanelOf, panelOf } from "@/lib/expertPanels";

const ACTION =
  "min-h-11 rounded-full bg-secondary px-3.5 text-[14.5px] font-semibold text-secondary-foreground";

type Action = { label: string; onClick: () => void };

function Message({
  title,
  body,
  actions,
  failed,
  alert,
}: {
  title: string;
  body: string;
  actions: Action[];
  /** Something could not be read: outlined, never filled. */
  failed?: boolean;
  alert?: boolean;
}) {
  const Box = failed ? CouldntCheck : "div";
  return (
    <Box
      role={alert ? "alert" : undefined}
      className={`my-3 max-w-xl ${failed ? "rounded-xl p-4" : ""}`}
    >
      <h2 className="text-[17px] font-bold">{title}</h2>
      <p className="mt-1 text-[14.5px] text-muted-foreground">{body}</p>
      <div className="mt-3 flex flex-wrap gap-2">
        {actions.map((a) => (
          <button
            key={a.label}
            type="button"
            className={ACTION}
            onClick={a.onClick}
          >
            {a.label}
          </button>
        ))}
      </div>
    </Box>
  );
}

const tryAgain = (onClick: () => void): Action => ({
  label: "Try again",
  onClick,
});

/** A read that failed, or a panel with nothing to fall back on. */
export function LoadFailed({
  panel,
  onRetry,
  alert,
}: {
  panel: ExpertPanel;
  onRetry: () => void;
  alert?: boolean;
}) {
  return (
    <Message
      failed
      alert={alert}
      title="Couldn't load waiver ranks"
      body={`${panelOf(panel).label} ranks are unavailable right now.`}
      actions={[tryAgain(onRetry)]}
    />
  );
}

type Ways = { onPanel: (panel: ExpertPanel) => void; onRising: () => void };
type NotReady = Exclude<WaiverRanks, ReadyWaiverRanks>;

// The other panel is asked for only here, and offered only once it has ranks.
function WaysOn({
  ranks,
  title,
  body,
  offerOther,
  onPanel,
  onRising,
}: Ways & {
  ranks: NotReady;
  title: string;
  body: (other: string) => string;
  offerOther: boolean;
}) {
  const otherPanel = otherPanelOf(ranks.panel);
  const other = useWaiverRanks(otherPanel, offerOther);
  const { label, plural } = panelOf(otherPanel);
  const has = offerOther && other.data?.state === "ready";
  const rising = { label: "See Rising", onClick: onRising };
  return (
    <Message
      title={title}
      body={body(has ? `${label} ${plural ? "have" : "has"} theirs, and ` : "")}
      actions={
        has
          ? [
              { label: `See ${label}`, onClick: () => onPanel(otherPanel) },
              rising,
            ]
          : [rising]
      }
    />
  );
}

/** Why the chosen panel has no ranks at all. */
export function NoRanks({
  ranks,
  onRetry,
  ...ways
}: Ways & { ranks: NotReady; onRetry: () => void }) {
  const { label, plural, needsKey } = panelOf(ranks.panel);
  if (ranks.state === "notPublished")
    return (
      <WaysOn
        {...ways}
        ranks={ranks}
        offerOther
        title={`${label} ${plural ? "haven't" : "hasn't"} published week ${ranks.week} yet`}
        body={(other) =>
          `Their ranks will show here once they're out. Meanwhile, ${other}Rising shows who people are adding.`
        }
      />
    );
  if (ranks.state === "offseason")
    return (
      <WaysOn
        {...ways}
        ranks={ranks}
        offerOther={false}
        title="No waiver ranks until the season starts"
        body={() => "Meanwhile, Rising shows who people are adding."}
      />
    );
  // Only a panel with a key can be not configured; for any other it can't be told why.
  if (ranks.state === "notConfigured" && needsKey)
    return (
      <WaysOn
        {...ways}
        ranks={ranks}
        offerOther
        title="Waiver ranks are not configured"
        body={() => "Set FantasyPros:ApiKey to turn them on."}
      />
    );
  return <LoadFailed panel={ranks.panel} onRetry={onRetry} />;
}

const POSITION_NAMES: Record<string, string> = {
  QB: "quarterbacks",
  RB: "running backs",
  WR: "wide receivers",
  TE: "tight ends",
  K: "kickers",
  DST: "defenses",
};

const named = (positions: string[]) =>
  new Intl.ListFormat("en-US").format(
    positions.map((p) => POSITION_NAMES[p] ?? p),
  );

const capitalised = (s: string) => s.charAt(0).toUpperCase() + s.slice(1);

const WEEK_MS = 7 * 24 * 60 * 60 * 1000;

// "Tuesday at 6:10 PM"; with the date once the weekday alone would not say which.
function updatedAt(utc: string): string {
  const at = new Date(utc);
  const old = Date.now() - at.getTime() >= WEEK_MS;
  const day = at.toLocaleDateString("en-US", {
    weekday: "long",
    ...(old && { month: "short", day: "numeric" }),
  });
  const time = at.toLocaleTimeString("en-US", {
    hour: "numeric",
    minute: "2-digit",
  });
  return `${day} at ${time}`;
}

const positionsWhere = (
  ranks: ReadyWaiverRanks,
  test: (r: WaiverRanking) => boolean,
) => ranks.positions.filter(test).map((r) => r.position);

const isStale = (r: WaiverRanking) => r.state === "ready" && r.isStale;

// Which positions could not be refreshed, and how old what is shown is.
function refreshFailure(ranks: ReadyWaiverRanks): string[] {
  const stale = positionsWhere(ranks, isStale);
  const all = ranks.positions.every((r) => r.state !== "ready" || r.isStale);
  const updated = ranks.lastUpdatedUtc
    ? [`Last updated ${updatedAt(ranks.lastUpdatedUtc)}.`]
    : [];
  return [
    `We couldn't refresh ${all || !stale.length ? "them" : named(stale)}.`,
    ...updated,
  ];
}

/** Ready ranks that are old, or missing a position that failed; nothing when neither. */
export function PartialNotice({
  ranks,
  onRetry,
}: {
  ranks: ReadyWaiverRanks;
  onRetry: () => void;
}) {
  const failed = positionsWhere(ranks, (r) => r.state === "unavailable");
  const old = ranks.isStale || ranks.positions.some(isStale);
  if (!old && failed.length === 0) return null;
  const missing = failed.length
    ? [`${capitalised(named(failed))} didn't load${old ? " at all" : ""}.`]
    : [];
  return (
    <Message
      failed
      title={
        old ? `These are week ${ranks.week} ranks` : "Some ranks didn't load"
      }
      body={[...(old ? refreshFailure(ranks) : []), ...missing].join(" ")}
      actions={[tryAgain(onRetry)]}
    />
  );
}

/** Where a capped panel's list is cut; nothing when every ranked player is shown. */
export function CapNote({ ranks }: { ranks: ReadyWaiverRanks }) {
  const { capped, label } = panelOf(ranks.panel);
  const cuts = ranks.positions.flatMap((r) =>
    r.state === "ready" && r.totalRanked > r.entries.length
      ? [`${r.position} top ${r.entries.length} of ${r.totalRanked}`]
      : [],
  );
  return capped && cuts.length > 0 ? (
    <p className="mt-2 text-xs text-muted-foreground">
      {`${label} list cut: ${cuts.join(", ")}.`}
    </p>
  ) : null;
}
