import type { ReactNode } from "react";
import { Link } from "react-router-dom";
import { PlayerPhoto } from "@/components/PlayerPhoto";
import { playerLink } from "@/lib/format";
import { isDefense } from "@/lib/playerImage";
import { teamWash } from "@/lib/teamWash";
import { cn } from "@/lib/utils";
import type { RosterPlayer } from "@/types/dtos";

/** A player who needs a decision: photo, name, one word at the right and lines under them. */
export function PlayerCard({
  player,
  aside,
  unchecked = false,
  children,
}: {
  player: RosterPlayer;
  aside: ReactNode;
  /** Something about them couldn't be read. */
  unchecked?: boolean;
  children: ReactNode;
}) {
  return (
    <li>
      <Link to={playerLink(player.playerId)} className="block rounded-2xl">
        <span
          className={cn(
            "flex min-h-[104px] overflow-hidden rounded-2xl bg-card",
            unchecked && "border-[1.5px] border-dashed border-unchecked",
          )}
          style={{ backgroundImage: teamWash(player.nflTeam) }}
        >
          <span className="relative w-[122px] flex-none">
            <PlayerPhoto
              player={player}
              className={cn(
                "absolute inset-x-0 text-[2rem] [font-stretch:75%]",
                isDefense(player.position)
                  ? "bottom-[17px] h-[70px]"
                  : "bottom-0 h-[98px]",
              )}
            />
          </span>
          <span className="min-w-0 flex-1 self-center py-[13px] pr-3.5 pl-1.5">
            <span className="flex flex-wrap items-baseline justify-between gap-x-2">
              <span className="text-lg leading-tight font-semibold text-heading wrap-break-word">
                {player.fullName}
              </span>
              <span className="ml-auto text-lg leading-tight font-bold [font-stretch:80%]">
                {aside}
              </span>
            </span>
            <span className="mt-0.5 block text-sm leading-snug text-muted-foreground">
              {children}
            </span>
          </span>
        </span>
      </Link>
    </li>
  );
}

export const CardList = ({
  label,
  children,
}: {
  label: string;
  children: ReactNode;
}) => (
  <ul aria-label={label} className="mx-3 grid gap-2 md:mx-0">
    {children}
  </ul>
);
