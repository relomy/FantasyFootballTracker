import { useState, useEffect } from "react";
import { useLeagueQuery } from "@/queries/league";
import type {
  League,
  Roster,
  WaiverEntry,
  TeamWithPlayers,
} from "@/types/dtos";
import { useRostersQuery } from "@/queries/roster";
import { useWaiversQuery } from "@/queries/waivers";
import { Card } from "@/components/ui/card";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Skeleton } from "@/components/ui/skeleton";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { Badge } from "@/components/ui/badge";
import { toast } from "sonner";

const STORAGE_KEY = "fft-demo-form";
type FormState = { provider: string; leagueId: string };

export default function LeagueDemo() {
  const [form, setForm] = useState<FormState>(() => {
    try {
      const saved = localStorage.getItem(STORAGE_KEY);
      return saved
        ? JSON.parse(saved)
        : { provider: "sleeper", leagueId: "demo-league" };
    } catch {
      return { provider: "sleeper", leagueId: "demo-league" };
    }
  });

  useEffect(() => {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(form));
  }, [form]);

  const { data, error, isFetching, refetch } = useLeagueQuery(
    form.provider,
    form.leagueId,
    false
  );

  // toast outcomes for league fetch
  useEffect(() => {
    if (!isFetching && data) {
      toast.success(`Loaded league: ${data.name}`);
    }
  }, [isFetching, data]);

  useEffect(() => {
    if (error) {
      const status = (error as any)?.status;
      if (status === 404) {
        toast.info(error.message ?? "League not found");
      } else {
        toast.error(error.message ?? "Failed to load league");
      }
    }
  }, [error]);

  return (
    <section className="space-y-4">
      <h2 className="text-lg font-semibold text-emerald-600">League</h2>

      <Card className="p-4">
        <form
          onSubmit={(e) => {
            e.preventDefault();
            void refetch();
          }}
          className="grid grid-cols-1 md:grid-cols-3 gap-3 items-end"
        >
          <div>
            <Label htmlFor="provider" className="mb-1 block">
              Provider
            </Label>
            <Input
              id="provider"
              value={form.provider}
              onChange={(e) => setForm({ ...form, provider: e.target.value })}
              placeholder="sleeper"
            />
          </div>

          <div>
            <Label htmlFor="leagueId" className="mb-1 block">
              League Id
            </Label>
            <Input
              id="leagueId"
              value={form.leagueId}
              onChange={(e) => setForm({ ...form, leagueId: e.target.value })}
              placeholder="1182720917335293952"
            />
          </div>

          <div className="md:justify-self-end">
            <Button type="submit" variant="default" disabled={isFetching}>
              {isFetching ? "Fetching…" : "Fetch"}
            </Button>
          </div>
        </form>
      </Card>

      {isFetching && <LoadingCard />}

      {error && (
        <Alert variant="destructive">
          <AlertTitle>Request failed</AlertTitle>
          <AlertDescription>
            {/* apiClient crafts a good message from ProblemDetails */}
            {error.message ?? "Something went wrong."}
          </AlertDescription>
        </Alert>
      )}

      {data && <LeagueCard league={data} />}
      {data && (
        <div className="space-y-6">
          <RostersSection provider={form.provider} leagueId={form.leagueId} />
          <WaiversSection provider={form.provider} leagueId={form.leagueId} />
        </div>
      )}
    </section>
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

export function RostersSection({
  provider,
  leagueId,
}: {
  provider: string;
  leagueId: string;
}) {
  const { data, isFetching, error } = useRostersQuery(provider, leagueId, true);

  useEffect(() => {
    if (!isFetching && data) {
      toast.success(`Loaded ${data.teams.length} teams`);
    }
  }, [isFetching, data]);

  return (
    <section className="space-y-3">
      <h3 className="font-semibold text-emerald-600">Rosters</h3>

      {isFetching && (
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
          {" "}
          {/* <-- clips inner borders to rounded corners */}
          {/* Use a normal div so the clip applies; ScrollArea viewport won’t clip by default */}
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
                          <Badge
                            key={p.playerId}
                            className="bg-emerald-700 text-white hover:bg-emerald-800"
                          >
                            {p.fullName} · {p.position}
                          </Badge>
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

export function WaiversSection({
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
    true
  );

  // success / empty info toasts
  useEffect(() => {
    if (!isFetching && data) {
      if (data.length === 0) {
        toast.info("No waivers found for the latest week.");
      } else {
        toast.success(
          `Loaded ${data.length} waiver entr${data.length === 1 ? "y" : "ies"}.`
        );
      }
    }
  }, [isFetching, data]);

  // error toast
  useEffect(() => {
    if (error) {
      toast.error(
        typeof error?.message === "string"
          ? error.message
          : "Failed to load waivers"
      );
    }
  }, [error]);

  return (
    <section className="space-y-3">
      <h3 className="font-semibold text-emerald-600">Waivers (latest)</h3>

      {isFetching && (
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
          {" "}
          {/* important */}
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
                            {w.playerAdded.fullName}{" "}
                            <span className="opacity-60">
                              ({w.playerAdded.position})
                            </span>
                          </div>
                        )}
                        {w.playerDropped && (
                          <div>
                            <span className="text-red-600">-</span>{" "}
                            {w.playerDropped.fullName}{" "}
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
