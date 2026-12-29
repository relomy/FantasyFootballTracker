// The league table: the order teams stand in and the one sentence that sums it up. A missing
// record or points total is left out, never read as zero.
import { formatPoints, formatRecord } from "@/lib/format";
import type { Team } from "@/types/dtos";

export type StandingRow = {
  team: Team;
  /** Null for a team with no record; they come last. */
  position: number | null;
  record: string | null;
  points: string | null;
  /** Points against the league's highest, 0 to 1; null with no points. */
  share: number | null;
};

/** A sentence that may open with a team's name, to be set apart. */
export type Said = { name: string | null; text: string };

export type Standings = { rows: StandingRow[]; say: Said | null };

const hasRecord = (t: Team) => t.wins != null && t.losses != null;

/** What teams are ranked on, most significant first; higher stands higher. */
const rankedOn = (t: Team): number[] => [
  ...(hasRecord(t) ? [1, t.wins ?? 0, t.ties ?? 0] : [0, 0, 0]),
  t.pointsFor ?? -Number.MAX_VALUE,
];

function order(a: Team, b: Team): number {
  const theirs = rankedOn(b);
  const apart = rankedOn(a)
    .map((value, i) => (theirs[i] ?? 0) - value)
    .find((difference) => difference !== 0);
  return apart ?? a.name.localeCompare(b.name);
}

export function ordinal(n: number): string {
  const teen = n % 100 > 10 && n % 100 < 14;
  const suffix = teen ? "th" : (["th", "st", "nd", "rd"][n % 10] ?? "th");
  return `${n}${suffix}`;
}

/** The only team with the most points; undefined on a tie or with none reported. */
function topScorer(teams: Team[]): Team | undefined {
  const most = Math.max(...teams.map((t) => t.pointsFor ?? -Infinity));
  const top = teams.filter((t) => t.pointsFor === most);
  return top.length === 1 ? top[0] : undefined;
}

function scorerPart(
  top: StandingRow,
  mine: boolean,
): { said: Said; done: boolean } {
  const { position, team } = top;
  const name = mine ? null : team.name;
  const says = (you: string, them: string) => ({
    said: { name, text: mine ? `You ${you}` : ` ${them}` },
    done: mine,
  });
  if (position === 1)
    return says("lead on record and points.", "leads on record and points.");
  if (position === null) return says("scored the most.", "scored the most.");
  const at = ordinal(position);
  return says(
    `scored the most but sit ${at}.`,
    `scored the most but sits ${at}.`,
  );
}

const sameRecord = (a: Team, b: Team) =>
  a.wins === b.wins && (a.ties ?? 0) === (b.ties ?? 0);

/** Whether the team is one of several level on the best record. */
function sharesLead(row: StandingRow, rows: StandingRow[]) {
  const best = rows[0]?.team;
  if (!best || row.position === null || !sameRecord(row.team, best))
    return false;
  const level = rows.filter(
    (r) => r.position !== null && sameRecord(r.team, best),
  );
  return level.length > 1;
}

/** Where a team stands on points; null with none, or when everyone level on them leads. */
function pointsPlace(row: StandingRow, rows: StandingRow[]): number | null {
  const points = row.team.pointsFor;
  if (points == null) return null;
  const above = rows.filter((r) => (r.team.pointsFor ?? -Infinity) > points);
  const level = rows.filter((r) => r.team.pointsFor === points);
  return above.length > 0 || level.length === 1 ? above.length + 1 : null;
}

function yourPart(row: StandingRow, rows: StandingRow[]): string | null {
  const record = sharesLead(row, rows) ? null : row.position;
  const points = pointsPlace(row, rows);
  if (record !== null && record === points)
    return `You're ${ordinal(record)} by record and points.`;
  const parts = [
    ...(record === null ? [] : [`${ordinal(record)} by record`]),
    ...(points === null ? [] : [`${ordinal(points)} by points`]),
  ];
  return parts.length ? `You're ${parts.join(" and ")}.` : null;
}

function sentence(rows: StandingRow[], mineId: string | null): Said | null {
  const top = topScorer(rows.map((r) => r.team));
  const topRow = rows.find((r) => r.team === top);
  const first = topRow && scorerPart(topRow, topRow.team.teamId === mineId);
  if (first?.done) return first.said;
  const mine = rows.find((r) => r.team.teamId === mineId);
  const yours = mine ? yourPart(mine, rows) : null;
  if (!first) return yours ? { name: null, text: yours } : null;
  return yours
    ? { name: first.said.name, text: `${first.said.text} ${yours}` }
    : first.said;
}

export function standings(teams: Team[], mineId: string | null): Standings {
  const most = Math.max(0, ...teams.map((t) => t.pointsFor ?? 0));
  const rows = teams.toSorted(order).map((team, i) => ({
    team,
    position: hasRecord(team) ? i + 1 : null,
    record: formatRecord(team),
    points: formatPoints(team.pointsFor),
    share:
      team.pointsFor == null
        ? null
        : most > 0
          ? Math.max(0, team.pointsFor / most)
          : 0,
  }));
  return { rows, say: sentence(rows, mineId) };
}
