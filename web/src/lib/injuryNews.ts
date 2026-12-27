// Which injuries to your starters are new since this device last looked. A status that couldn't
// be read keeps what was remembered and never counts as "no news" (ADR 0004).
import { injuryOf, injuryRead, type Injury } from "@/lib/injury";
import type { RosterPlayer } from "@/types/dtos";

/** Your team in a league as read now; a null team is one that couldn't be read. */
export type TeamRead = {
  key: string;
  team: { teamId: string; players: RosterPlayer[] } | null;
};

/** What is remembered per league: the injured players on your team, by id. */
export type Seen = Record<
  string,
  { teamId: string; injuries: Record<string, string> }
>;

export type NewInjury = {
  player: RosterPlayer;
  injury: Injury;
  /** Keys of the leagues they start in where it is new, in the order given. */
  leagues: string[];
};

export type InjuryNews = {
  /** New to your starters, worst first. */
  rows: NewInjury[];
  /** Injured starters with nothing to compare with, and the keys of the leagues they start in. */
  uncompared: { count: number; leagues: string[] };
  /** Whether any league had something remembered for your team. */
  compared: boolean;
  /** Keys of the leagues read in full. */
  clear: string[];
  /** Keys of the leagues with something that couldn't be read. */
  unchecked: string[];
  /** What to remember now. */
  next: Seen;
};

/** Never read, so whatever it turns out to be isn't news. */
const UNREAD = "?";

const WORSE: Record<string, number> = { Q: 1, D: 2, IR: 4, PUP: 4, SUS: 4 };
const rank = (code: string | undefined) =>
  injuryOf(code) ? (WORSE[code ?? ""] ?? 3) : 0;

type Hurt = {
  player: RosterPlayer;
  injury: Injury;
  fresh: boolean;
  /** Nothing was remembered to compare this player with. */
  uncompared: boolean;
};

/** `was` is what is remembered for this player; `baseline` whether anything is for the team. */
function readPlayer(
  player: RosterPlayer,
  was: string | undefined,
  baseline: boolean,
): { remember?: string; gap?: true; hurt?: Hurt } {
  const read = injuryRead(player.injuryStatus);
  if (!read.known)
    return { gap: true, remember: was ?? (baseline ? "" : UNREAD) };
  const injury = injuryOf(read.code);
  if (!injury) return {};
  const uncompared = !baseline || was === UNREAD;
  const fresh = !uncompared && rank(injury.code) > rank(was);
  return {
    remember: injury.code,
    hurt: { player, injury, fresh, uncompared },
  };
}

function readTeam(
  team: NonNullable<TeamRead["team"]>,
  before: Seen[string] | undefined,
) {
  const baseline = before?.teamId === team.teamId ? before.injuries : null;
  const reads = team.players.map((player) => ({
    id: player.playerId,
    ...readPlayer(player, baseline?.[player.playerId], !!baseline),
  }));
  const hurt = reads.flatMap((r) => r.hurt ?? []);
  // A player the provider can't place may or may not be starting.
  const unplaced = hurt.some(
    ({ player, fresh, uncompared }) =>
      !isPlaced(player) && (fresh || uncompared),
  );
  return {
    compared: !!baseline,
    injuries: Object.fromEntries(
      reads.flatMap((r) =>
        r.remember === undefined ? [] : [[r.id, r.remember]],
      ),
    ),
    starters: hurt.filter(({ player }) => player.slot === "starter"),
    gap: unplaced || reads.some((r) => r.gap),
  };
}

const isPlaced = ({ slot }: RosterPlayer) =>
  slot !== undefined && slot !== "unknown";

/** One row per player, however many leagues they are newly hurt in. */
function newRows(starters: (Hurt & { key: string })[]): NewInjury[] {
  const found = new Map<string, NewInjury>();
  for (const { player, injury, fresh, key } of starters) {
    if (!fresh) continue;
    const row = found.get(player.playerId);
    if (row) row.leagues.push(key);
    else found.set(player.playerId, { player, injury, leagues: [key] });
  }
  return [...found.values()].toSorted(
    (a, b) =>
      rank(b.injury.code) - rank(a.injury.code) ||
      a.player.fullName.localeCompare(b.player.fullName),
  );
}

export function injuryNews(before: Seen | null, reads: TeamRead[]): InjuryNews {
  const next: Seen = { ...before };
  const starters: (Hurt & { key: string })[] = [];
  const clear: string[] = [];
  const unchecked: string[] = [];
  let compared = false;
  for (const { key, team } of reads) {
    if (!team) {
      unchecked.push(key);
      continue;
    }
    const read = readTeam(team, before?.[key]);
    next[key] = { teamId: team.teamId, injuries: read.injuries };
    compared ||= read.compared;
    starters.push(...read.starters.map((s) => ({ ...s, key })));
    (read.gap ? unchecked : clear).push(key);
  }
  const uncompared = starters.filter((s) => s.uncompared);
  return {
    rows: newRows(starters),
    uncompared: {
      count: new Set(uncompared.map((s) => s.player.playerId)).size,
      leagues: [...new Set(uncompared.map((s) => s.key))],
    },
    compared,
    clear,
    unchecked,
    next,
  };
}
