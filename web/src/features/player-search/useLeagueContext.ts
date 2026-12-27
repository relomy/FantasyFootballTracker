import { useMemo } from "react";
import { useLeaguesQuery } from "@/queries/leagues";
import { buildLeagueMeta } from "@/lib/leagueMeta";
import type { ConfiguredLeague } from "@/types/dtos";

const NONE: ConfiguredLeague[] = [];

/** Configured leagues plus their display metadata (code). */
export function useLeagueContext() {
  const read = useLeaguesQuery();
  const leagues = read.data ?? NONE;
  const meta = useMemo(() => buildLeagueMeta(leagues), [leagues]);
  return { leagues, meta, pending: read.isPending, failed: read.isError };
}
