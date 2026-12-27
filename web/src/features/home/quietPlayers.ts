// The players both Expert panels rank who aren't being added, and which source keeps that from
// being said. The panels' ranks are never combined: the default panel's order is the order.
import { DEFAULT_PANEL, otherPanelOf, panelOf } from "@/lib/expertPanels";
import type {
  ExpertPanel,
  ReadyWaiverRanks,
  WaiverRankEntry,
  WaiverRanks,
} from "@/types/dtos";

export type PanelRead = { data?: WaiverRanks; isError: boolean };

type Panel =
  | { state: "ready"; ranks: ReadyWaiverRanks }
  | { state: "loading" | "failed" }
  /** `said`: a sentence on why the panel has no ranks to read. */
  | { state: "none"; said: string };

function noRanks(panel: ExpertPanel, data: WaiverRanks): Panel {
  const { label, plural, needsKey } = panelOf(panel);
  const has = plural ? "have" : "has";
  if (data.state === "notPublished")
    return {
      state: "none",
      said: `${label} ${has}n't published week ${data.week} ranks yet.`,
    };
  if (data.state === "offseason")
    return {
      state: "none",
      said: `${label} ${has} no ranks in the offseason.`,
    };
  // Only a panel with a key can be not set up; for any other it can't be told why.
  return data.state === "notConfigured" && needsKey
    ? { state: "none", said: `${label} isn't set up.` }
    : { state: "failed" };
}

function readyPanel(panel: ExpertPanel, ranks: ReadyWaiverRanks): Panel {
  if (ranks.positions.some((p) => p.state === "ready"))
    return { state: "ready", ranks };
  return ranks.positions.some((p) => p.state === "unavailable")
    ? { state: "failed" }
    : noRanks(panel, {
        panel,
        state: "notPublished",
        week: ranks.week,
      });
}

function panelState(panel: ExpertPanel, { data, isError }: PanelRead): Panel {
  if (isError) return { state: "failed" };
  if (!data) return { state: "loading" };
  return data.state === "ready"
    ? readyPanel(panel, data)
    : noRanks(panel, data);
}

// What a ready answer is still missing: a position that didn't load, or ranks that are old.
function gapsIn(panel: ExpertPanel, ranks: ReadyWaiverRanks): string[] {
  const { label } = panelOf(panel);
  const unread = ranks.positions
    .filter((p) => p.state === "unavailable")
    .map((p) => p.position);
  const said = unread.length
    ? [`Couldn't check ${label} ${unread.join(", ")} ranks.`]
    : [];
  const stale =
    ranks.isStale ||
    ranks.positions.some((p) => p.state === "ready" && p.isStale);
  return stale ? [...said, `${label} ranks may be out of date.`] : said;
}

const byPlayer = (ranks: ReadyWaiverRanks) =>
  ranks.positions.flatMap((p, position) =>
    p.state === "ready"
      ? p.entries.flatMap((entry) =>
          entry.player ? [{ entry, player: entry.player, position }] : [],
        )
      : [],
  );

// "RB12" is 12.
const numberOf = ({ waiverRank }: WaiverRankEntry) =>
  Number(/\d+$/.exec(waiverRank)?.[0] ?? Infinity);

function inBoth(
  first: ReadyWaiverRanks,
  second: ReadyWaiverRanks,
  added: ReadonlySet<string>,
): WaiverRankEntry[] {
  const other = new Set(byPlayer(second).map((r) => r.player.playerId));
  return byPlayer(first)
    .filter(
      ({ player }) => other.has(player.playerId) && !added.has(player.playerId),
    )
    .toSorted(
      (a, b) =>
        numberOf(a.entry) - numberOf(b.entry) ||
        a.position - b.position ||
        a.player.fullName.localeCompare(b.player.fullName),
    )
    .map((r) => r.entry);
}

export type QuietPlayers =
  | { state: "loading" }
  /** `said`: a sentence per missing source. */
  | { state: "missing"; said: string[] }
  | {
      state: "ready";
      entries: WaiverRankEntry[];
      notes: string[];
      /** A position's ranks didn't load, so someone could be missing. */
      unread: boolean;
    };

/** `added` is null when today's adds could not be read. */
export function quietPlayers(
  added: ReadonlySet<string> | "loading" | null,
  reads: Record<ExpertPanel, PanelRead>,
): QuietPlayers {
  const order = [DEFAULT_PANEL, otherPanelOf(DEFAULT_PANEL)];
  const panels = order.map((panel) => ({
    panel,
    answer: panelState(panel, reads[panel]),
  }));
  const failed = [
    ...(added === null ? ["Sleeper's adds"] : []),
    ...panels
      .filter((p) => p.answer.state === "failed")
      .map((p) => panelOf(p.panel).label),
  ];
  const said = [
    ...(failed.length ? [`Couldn't check ${failed.join(" and ")}.`] : []),
    ...panels.flatMap(({ answer }) =>
      answer.state === "none" ? [answer.said] : [],
    ),
  ];
  if (said.length) return { state: "missing", said };
  const [first, second] = panels.flatMap(({ panel, answer }) =>
    answer.state === "ready" ? [{ panel, ranks: answer.ranks }] : [],
  );
  if (added === null || added === "loading" || !first || !second)
    return { state: "loading" };
  return {
    state: "ready",
    entries: inBoth(first.ranks, second.ranks, added),
    unread: [first, second].some((p) =>
      p.ranks.positions.some((r) => r.state === "unavailable"),
    ),
    notes: [
      ...gapsIn(first.panel, first.ranks),
      ...gapsIn(second.panel, second.ranks),
    ],
  };
}
