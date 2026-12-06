import type { LeagueMetaMap } from "@/lib/leagueMeta";
import type { ViewingAsTeams } from "@/lib/ownershipStates";

/** What a Market row needs to label a league: its identity and my Viewing-as team in it. */
export type MarketLens = { meta: LeagueMetaMap; viewingAs: ViewingAsTeams };
