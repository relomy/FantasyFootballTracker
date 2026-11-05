import { useMemo } from "react";
import { useLeaguesQuery } from "@/queries/leagues";
import { buildLeagueMeta } from "@/lib/leagueMeta";
import type { ConfiguredLeague } from "@/types/dtos";

const NONE: ConfiguredLeague[] = [];

/** Configured leagues plus their display metadata (code, hue). */
export function useLeagueContext() {
  const leagues = useLeaguesQuery().data ?? NONE;
  const meta = useMemo(() => buildLeagueMeta(leagues), [leagues]);
  return { leagues, meta };
}
