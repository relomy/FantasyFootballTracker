import { formatRecord } from "@/lib/format";
import { providerName } from "@/lib/providerName";
import type { Team } from "@/types/dtos";
import { sectionHeading } from "./sectionHeading";

/** Every team in the league, by name, for the user to say which is theirs (never guessed). */
export function TeamChooser({
  provider,
  teams,
  onPick,
  onCancel,
}: {
  provider: string;
  teams: Team[];
  onPick: (teamId: string) => void;
  /** Set when changing a team already picked. */
  onCancel?: () => void;
}) {
  const sorted = teams.toSorted(
    (a, b) => a.name.localeCompare(b.name) || a.owner.localeCompare(b.owner),
  );
  return (
    <section aria-labelledby="which-team-h" className="-mx-4 md:mx-0">
      <div className="px-4 pb-3">
        <h2 id="which-team-h" className={sectionHeading}>
          Which team is yours?
        </h2>
        <p className="text-[0.9375rem] leading-relaxed text-muted-foreground">
          {onCancel
            ? "Pick once and we’ll remember."
            : `We couldn’t tell from your ${providerName(provider)} account. Pick once and we’ll remember.`}
        </p>
        {onCancel && (
          <button
            type="button"
            onClick={onCancel}
            className="text-sm text-muted-foreground underline underline-offset-2 hover:text-foreground"
          >
            Keep current team
          </button>
        )}
      </div>
      <ul className="border-t border-border">
        {sorted.map((team) => (
          <li key={team.teamId} className="border-b border-border">
            <button
              type="button"
              onClick={() => onPick(team.teamId)}
              className="flex min-h-[60px] w-full items-center justify-between gap-3 px-4 py-2 text-left hover:bg-muted/40"
            >
              <span className="min-w-0 wrap-break-word">
                <span className="block text-base font-semibold text-heading">
                  {team.name}
                </span>
                <span className="block text-sm text-muted-foreground">
                  {team.owner}
                </span>
              </span>
              <span className="shrink-0 text-muted-foreground">
                {formatRecord(team)?.replaceAll("-", "–")}
              </span>
            </button>
          </li>
        ))}
      </ul>
    </section>
  );
}
