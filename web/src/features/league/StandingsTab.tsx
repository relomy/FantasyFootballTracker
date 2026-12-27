import { standings, type StandingRow } from "@/lib/standings";
import { cn } from "@/lib/utils";
import type { Team } from "@/types/dtos";
import { Summary } from "./Summary";

function Row({
  row: { team, position, record, points, share },
  mine,
  onView,
}: {
  row: StandingRow;
  mine: boolean;
  onView: () => void;
}) {
  return (
    <li>
      <button
        type="button"
        onClick={onView}
        className="grid min-h-11 w-full grid-cols-[18px_minmax(0,1fr)_3.5rem] items-center gap-x-2 rounded-md py-1 text-left"
      >
        <span className="text-[0.84375rem] text-muted-foreground">
          {position}
        </span>
        <span
          className={cn(
            "relative flex min-h-9 items-center px-2.5 py-1 text-[0.96875rem] leading-tight font-semibold wrap-break-word",
            mine && "font-bold text-yours-cell-foreground",
          )}
        >
          {share !== null && (
            <span
              aria-hidden="true"
              data-testid="points-bar"
              className={cn(
                "absolute inset-y-0 left-0 rounded-md bg-linear-to-r",
                mine
                  ? "from-yours-cell/80 to-yours-cell"
                  : "from-muted/55 to-muted",
              )}
              style={{ width: `${share * 100}%` }}
            />
          )}
          <span className="relative min-w-0">
            {team.name}
            {mine && <span className="sr-only"> (you)</span>}
          </span>
        </span>
        <span className="text-right leading-none">
          {record ? (
            <span className="type-number block text-[1.1875rem] text-heading">
              {record}
            </span>
          ) : (
            <span className="block text-[0.8125rem] text-muted-foreground">
              No record yet
            </span>
          )}
          <span className="block text-[0.8125rem] leading-tight text-muted-foreground">
            {points ?? "No points yet"}
          </span>
        </span>
      </button>
    </li>
  );
}

/** Every team in order, each a way into that team. */
export function StandingsTab({
  teams,
  mineId,
  onView,
}: {
  teams: Team[];
  mineId: string | null;
  onView: (teamId: string) => void;
}) {
  const { rows, say } = standings(teams, mineId);
  return (
    <>
      {say ? <Summary said={say} /> : <div className="h-4" />}
      <ol aria-label="Standings">
        {rows.map((row) => (
          <Row
            key={row.team.teamId}
            row={row}
            mine={row.team.teamId === mineId}
            onView={() => onView(row.team.teamId)}
          />
        ))}
      </ol>
    </>
  );
}
