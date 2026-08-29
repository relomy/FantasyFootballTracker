import { useEffect } from "react";
import { Link, useNavigate, useParams } from "react-router-dom";
import { useLeaguesQuery } from "@/queries/leagues";
import { useLeagueQuery } from "@/queries/league";
import { useRostersQuery } from "@/queries/roster";
import { useWaiversQuery } from "@/queries/waivers";
import { leaguePath, writeLastLeague } from "@/lib/leaguePrefs";
import type { ConfiguredLeague, League } from "@/types/dtos";
import { Card } from "@/components/ui/card";
import { Label } from "@/components/ui/label";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Skeleton } from "@/components/ui/skeleton";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { Badge } from "@/components/ui/badge";

const KEY_SEP = "::";
const refKey = (provider: string, leagueId: string) =>
  `${provider}${KEY_SEP}${leagueId}`;

export default function LeaguePage() {
  const { provider = "", leagueId = "" } = useParams();
  const navigate = useNavigate();

  const leaguesQuery = useLeaguesQuery();
  const leagues = leaguesQuery.data ?? [];

  // URL is the source of truth; mirror the current selection into localStorage
  // so `/` can redirect back to it next visit.
  useEffect(() => {
    if (provider && leagueId) writeLastLeague({ provider, leagueId });
  }, [provider, leagueId]);

  const league = useLeagueQuery(provider, leagueId);

  function onPick(value: string) {
    const [nextProvider, nextLeagueId] = value.split(KEY_SEP);
    if (!nextProvider || !nextLeagueId) return;
    navigate(leaguePath({ provider: nextProvider, leagueId: nextLeagueId }));
  }

  return (
    <section className="space-y-4">
      <h2 className="text-2xl font-semibold">League</h2>

      <Card className="p-4">
        <div className="max-w-md">
          <Label htmlFor="league-picker" className="mb-1 block">
            League
          </Label>
          <LeaguePicker
            leagues={leagues}
            loading={leaguesQuery.isPending}
            error={leaguesQuery.error?.message}
            value={
              provider && leagueId ? refKey(provider, leagueId) : undefined
            }
            onPick={onPick}
          />
        </div>
      </Card>

      {league.isFetching && !league.data && <LoadingCard />}

      {league.error && (
        <Alert variant="destructive">
          <AlertTitle>Request failed</AlertTitle>
          <AlertDescription>
            {league.error.message ?? "Something went wrong."}
          </AlertDescription>
        </Alert>
      )}

      {league.data && <LeagueCard league={league.data} />}

      {league.data && (
        <div className="space-y-6">
          <RostersSection provider={provider} leagueId={leagueId} />
          <WaiversSection provider={provider} leagueId={leagueId} />
        </div>
      )}
    </section>
  );
}

function LeaguePicker({
  leagues,
  loading,
  error,
  value,
  onPick,
}: {
  leagues: ConfiguredLeague[];
  loading: boolean;
  error?: string;
  value?: string;
  onPick: (value: string) => void;
}) {
  if (loading) return <Skeleton className="h-9 w-full" />;

  if (error) {
    return (
      <Alert variant="destructive">
        <AlertDescription>{error}</AlertDescription>
      </Alert>
    );
  }

  if (leagues.length === 0) {
    return (
      <p className="text-sm opacity-70">No leagues configured on the server.</p>
    );
  }

  return (
    <Select value={value} onValueChange={onPick}>
      <SelectTrigger id="league-picker">
        <SelectValue placeholder="Select a league…" />
      </SelectTrigger>
      <SelectContent>
        {leagues.map((l) => (
          <SelectItem
            key={refKey(l.provider, l.leagueId)}
            value={refKey(l.provider, l.leagueId)}
          >
            {l.name} ({l.provider})
          </SelectItem>
        ))}
      </SelectContent>
    </Select>
  );
}

function LeagueCard({ league }: { league: League }) {
  return (
    <Card className="p-4 text-sm">
      <div className="mb-2 font-semibold text-emerald-600">{league.name}</div>
      <div className="opacity-80 grid grid-cols-1 sm:grid-cols-2 gap-y-1">
        <div>
          <span className="opacity-70">LeagueId:</span> {league.leagueId}
        </div>
        <div>
          <span className="opacity-70">Season:</span> {league.season}
        </div>
        <div>
          <span className="opacity-70">Platform:</span> {league.platform}
        </div>
        <div>
          <span className="opacity-70">Sport:</span> {league.sport}
        </div>
      </div>
    </Card>
  );
}

function LoadingCard() {
  return (
    <Card className="p-4">
      <div className="space-y-2">
        <Skeleton className="h-4 w-40" />
        <Skeleton className="h-4 w-72" />
        <Skeleton className="h-4 w-56" />
      </div>
    </Card>
  );
}

/* -------------------- Rosters -------------------- */

function RostersSection({
  provider,
  leagueId,
}: {
  provider: string;
  leagueId: string;
}) {
  const { data, isFetching, error } = useRostersQuery(provider, leagueId, true);

  return (
    <section className="space-y-3">
      <h3 className="font-semibold text-emerald-600">Rosters</h3>

      {isFetching && !data && (
        <Card className="p-4 text-sm opacity-70">Loading rosters…</Card>
      )}

      {error && (
        <Alert variant="destructive">
          <AlertDescription>
            ⚠️ {error.message ?? "Failed to load rosters"}
          </AlertDescription>
        </Alert>
      )}

      {data && (
        <Card className="p-0 overflow-hidden">
          <div className="max-h-[520px] overflow-auto">
            <Table className="w-full">
              <TableHeader className="bg-emerald-50 dark:bg-emerald-950">
                <TableRow className="border-b">
                  <TableHead className="w-40 text-emerald-900 dark:text-emerald-200">
                    Team
                  </TableHead>
                  <TableHead className="text-emerald-900 dark:text-emerald-200">
                    Owner
                  </TableHead>
                  <TableHead className="text-emerald-900 dark:text-emerald-200">
                    Players (first 8)
                  </TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {data.teams.map((t) => (
                  <TableRow
                    key={t.team.teamId}
                    className="border-b last:border-0"
                  >
                    <TableCell className="font-medium">{t.team.name}</TableCell>
                    <TableCell className="text-sm opacity-80">
                      {t.team.owner}
                    </TableCell>
                    <TableCell>
                      <div className="flex flex-wrap gap-2">
                        {t.players.slice(0, 8).map((p) => (
                          <Link
                            key={p.playerId}
                            to={`/player?playerId=${encodeURIComponent(p.playerId)}`}
                            className="rounded-md focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
                          >
                            <Badge className="bg-emerald-700 text-white hover:bg-emerald-800">
                              {p.fullName} · {p.position}
                            </Badge>
                          </Link>
                        ))}
                        {t.players.length > 8 && (
                          <span className="text-xs opacity-60">
                            +{t.players.length - 8} more
                          </span>
                        )}
                      </div>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </div>
        </Card>
      )}
    </section>
  );
}

/* -------------------- Waivers -------------------- */

function WaiversSection({
  provider,
  leagueId,
}: {
  provider: string;
  leagueId: string;
}) {
  const { data, isFetching, error } = useWaiversQuery(
    provider,
    leagueId,
    undefined,
    true,
  );

  return (
    <section className="space-y-3">
      <h3 className="font-semibold text-emerald-600">Waivers (latest)</h3>

      {isFetching && !data && (
        <Card className="p-4 text-sm opacity-70">Loading waivers…</Card>
      )}

      {error && (
        <Alert variant="destructive">
          <AlertDescription>
            ⚠️ {error.message ?? "Failed to load waivers"}
          </AlertDescription>
        </Alert>
      )}

      {data && (
        <Card className="p-0 overflow-hidden">
          {data.length === 0 ? (
            <div className="p-4 text-sm opacity-70">No waivers.</div>
          ) : (
            <div className="max-h-[520px] overflow-auto">
              <Table className="w-full">
                <TableHeader className="bg-emerald-50 dark:bg-emerald-950">
                  <TableRow className="border-b">
                    <TableHead className="text-emerald-900 dark:text-emerald-200">
                      Player
                    </TableHead>
                    <TableHead className="text-emerald-900 dark:text-emerald-200">
                      Status
                    </TableHead>
                    <TableHead className="text-emerald-900 dark:text-emerald-200">
                      Team
                    </TableHead>
                    <TableHead className="w-24 text-right text-emerald-900 dark:text-emerald-200">
                      Bid
                    </TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {data.map((w, i) => (
                    <TableRow
                      key={`${w.playerAdded?.playerId ?? w.playerDropped?.playerId ?? "none"}-${i}`}
                      className="border-b last:border-0"
                    >
                      <TableCell className="font-medium">
                        {w.playerAdded && (
                          <div>
                            <span className="text-emerald-600">+</span>{" "}
                            <Link
                              to={`/player?playerId=${encodeURIComponent(w.playerAdded.playerId)}`}
                              className="hover:underline"
                            >
                              {w.playerAdded.fullName}
                            </Link>{" "}
                            <span className="opacity-60">
                              ({w.playerAdded.position})
                            </span>
                          </div>
                        )}
                        {w.playerDropped && (
                          <div>
                            <span className="text-red-600">-</span>{" "}
                            <Link
                              to={`/player?playerId=${encodeURIComponent(w.playerDropped.playerId)}`}
                              className="hover:underline"
                            >
                              {w.playerDropped.fullName}
                            </Link>{" "}
                            <span className="opacity-60">
                              ({w.playerDropped.position})
                            </span>
                          </div>
                        )}
                        {!w.playerAdded && !w.playerDropped && "—"}
                      </TableCell>
                      <TableCell className="capitalize">
                        <span
                          className={
                            w.status === "claimed"
                              ? "text-emerald-600"
                              : "text-yellow-600"
                          }
                        >
                          {w.status}
                        </span>
                      </TableCell>
                      <TableCell className="text-sm">
                        {w.addedByTeamName ?? w.addedByTeamId ?? "—"}
                        {w.addedByTeamId ? (
                          <span className="opacity-60">
                            {" "}
                            ({w.addedByTeamId})
                          </span>
                        ) : null}
                      </TableCell>
                      <TableCell className="text-right">
                        {typeof w.bidAmount === "number"
                          ? `$${w.bidAmount}`
                          : "—"}
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </div>
          )}
        </Card>
      )}
    </section>
  );
}
