// Another team shown in place of yours, held in the URL so Back returns. It is never the pick.
import { useCallback, useEffect, useRef } from "react";
import { useLocation, useNavigate, useSearchParams } from "react-router-dom";
import type { TeamWithPlayers } from "@/types/dtos";

const PARAM = "team";

/** The top of the page: the bar naming the viewed team, else the league's name. */
const toTop = (bar: HTMLElement | null) => {
  window.scrollTo(0, 0);
  (bar ?? document.querySelector("h1"))?.focus({ preventScroll: true });
};

export function useViewedTeam(
  entries: TeamWithPlayers[],
  mineId: string | undefined,
) {
  const [params, setParams] = useSearchParams();
  // Set by the tap that left your team, so Back is known to lead there.
  const state: unknown = useLocation().state;
  const fromYours =
    typeof state === "object" && state !== null && "fromYours" in state;
  const navigate = useNavigate();
  const id = params.get(PARAM);
  const viewed =
    id === mineId ? undefined : entries.find((e) => e.team.teamId === id);

  // Only a tap moves the page; arriving by Back or a link leaves it where it is.
  const tapped = useRef(false);
  const bar = useRef<HTMLDivElement>(null);
  useEffect(() => {
    if (!tapped.current) return;
    tapped.current = false;
    toTop(bar.current);
  }, [id]);

  const back = useCallback(() => {
    if (fromYours) return void navigate(-1);
    setParams(
      (p) => {
        p.delete(PARAM);
        return p;
      },
      { replace: true },
    );
  }, [fromYours, navigate, setParams]);

  const view = (teamId: string) => {
    if (teamId === mineId) {
      if (!viewed) return toTop(null);
      tapped.current = true;
      return back();
    }
    if (teamId === viewed?.team.teamId) return toTop(bar.current);
    tapped.current = true;
    setParams(
      (p) => {
        p.set(PARAM, teamId);
        return p;
      },
      // One step back from any viewed team is yours.
      { replace: !!viewed, state: viewed ? state : { fromYours: true } },
    );
  };

  return { viewed, view, back, bar };
}
