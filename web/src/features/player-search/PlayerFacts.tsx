import type { ReactNode } from "react";
import { BYE_REASON_LABEL } from "@/lib/byeReasons";
import type { PlayerDetail } from "@/types/dtos";

const Fact = ({ children }: { children: ReactNode }) => (
  <li className="[&>b]:font-semibold [&>b]:text-foreground">{children}</li>
);

function Years({ years }: { years: number }) {
  if (years === 0) return <b>Rookie</b>;
  return (
    <>
      <b>{years}</b> {years === 1 ? "year" : "years"} in the NFL
    </>
  );
}

function Bye({ bye }: { bye: NonNullable<PlayerDetail["byeWeek"]> }) {
  if (bye.state === "unknown")
    return (
      <Fact>
        Bye week{" "}
        <span className="rounded-md border border-dashed border-unchecked px-1.5 text-foreground">
          {BYE_REASON_LABEL[bye.reason]}
        </span>
      </Fact>
    );
  return bye.value == null ? null : (
    <Fact>
      Bye week <b>{bye.value}</b>
    </Fact>
  );
}

/** Age, years in the NFL and bye week; whatever the player doesn't have is left out. */
export function PlayerFacts({ player }: { player: PlayerDetail }) {
  const { age, yearsExperience: years, byeWeek } = player;
  const bye =
    !!byeWeek && (byeWeek.state === "unknown" || byeWeek.value != null);
  if (age == null && years == null && !bye) return null;
  return (
    <ul className="flex flex-wrap gap-x-[18px] gap-y-1 border-b border-border px-4 py-[13px] text-[14.5px] text-muted-foreground">
      {age != null && (
        <Fact>
          Age <b>{age}</b>
        </Fact>
      )}
      {years != null && (
        <Fact>
          <Years years={years} />
        </Fact>
      )}
      {byeWeek && <Bye bye={byeWeek} />}
    </ul>
  );
}
