import {
  useCallback,
  useState,
  type CSSProperties,
  type ReactNode,
} from "react";
import { PlayerPhoto } from "@/components/PlayerPhoto";
import { teamCode } from "@/lib/format";
import { injuryOf, SEVERITY_TONE } from "@/lib/injury";
import { nflTeamColor } from "@/lib/nflTeamColors";
import { isDefense } from "@/lib/playerImage";
import { cn } from "@/lib/utils";
import type { PlayerDetail } from "@/types/dtos";

/** The header's height with a photo, held while the player loads so the page doesn't jump. */
const TALL = "min-h-[240px]";

function Name({ player, failed }: { player?: PlayerDetail; failed?: boolean }) {
  if (failed) return null;
  if (!player)
    return (
      <div aria-hidden="true" className="animate-pulse">
        <div className="mb-2 h-7 w-44 rounded-md bg-muted" />
        <div className="h-4 w-24 rounded-md bg-muted" />
      </div>
    );
  const injury = injuryOf(player.injuryStatus);
  return (
    <>
      <h2 className="text-balance pb-1.5 text-[29px] font-bold leading-[1.04] [font-stretch:76%] text-heading">
        {player.fullName}
      </h2>
      <p className="text-[15px] font-[560] text-foreground">
        {`${player.position} ${teamCode(player.nflTeam)}`}
        {injury && (
          <>
            {", "}
            <span className={SEVERITY_TONE[injury.severity]}>
              {injury.label}
            </span>
          </>
        )}
      </p>
    </>
  );
}

// A custom property isn't in CSSProperties' own keys, so the object is widened by annotation.
const teamVariable = (
  colour: string | null | undefined,
): CSSProperties & Record<"--team", string | undefined> => ({
  "--team": colour ?? undefined,
});

// Whether the header has a photo and a team colour to show; a failed photo counts as none.
function usePicture(player: PlayerDetail | undefined) {
  const [missing, setMissing] = useState<string | null>(null);
  const id = player?.playerId;
  const onMissing = useCallback(() => setMissing(id ?? null), [id]);
  const colour = player && nflTeamColor(player.nflTeam);
  return { colour, pictured: !!colour && missing !== id, onMissing };
}

/**
 * The photo on a wash of the NFL team's colour; a shorter, plain header without either. The wash
 * ends above the name, which keeps its contrast whatever the team's colour.
 */
export function PlayerHeader({
  player,
  failed,
  back,
}: {
  player?: PlayerDetail;
  /** The player couldn't be read, so there is nothing to hold room for. */
  failed?: boolean;
  back: ReactNode;
}) {
  const { colour, pictured, onMissing } = usePicture(player);
  const short = failed || (!!player && !pictured);
  return (
    <header
      data-pictured={pictured || undefined}
      style={teamVariable(colour)}
      className={cn("relative flex flex-col", short ? "bg-card" : TALL)}
    >
      <div
        className={cn(
          "flex-1",
          pictured &&
            "min-h-[150px] bg-[linear-gradient(180deg,color-mix(in_srgb,var(--team)_48%,transparent),transparent)]",
        )}
      >
        {back}
      </div>
      {pictured && player && (
        <PlayerPhoto
          key={player.playerId}
          player={player}
          onMissing={onMissing}
          className={cn(
            "!absolute bottom-0 right-0 w-[48%]",
            isDefense(player.position) ? "h-[150px]" : "h-[220px]",
          )}
        />
      )}
      <div
        className={cn(
          "relative px-4 pb-3.5",
          pictured ? "w-[52%]" : "w-full pt-2",
        )}
      >
        <Name player={player} failed={failed} />
      </div>
    </header>
  );
}
