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

  return (
    <section className="space-y-4">
      <h2 className="text-lg font-semibold">League Demo</h2>

      <form
        onSubmit={(e) => {
          e.preventDefault();
          void refetch();
        }}
        className="flex items-end gap-3"
      >
        <div>
          <label className="block text-xs opacity-70 mb-1">Provider</label>
          <input
            value={form.provider}
            onChange={(e) => setForm({ ...form, provider: e.target.value })}
            className="rounded-md border border-zinc-300 bg-white px-3 py-2 text-sm dark:border-zinc-700 dark:bg-zinc-900"
            placeholder="sleeper"
          />
        </div>
        <div>
          <label className="block text-xs opacity-70 mb-1">League Id</label>
          <input
            value={form.leagueId}
            onChange={(e) => setForm({ ...form, leagueId: e.target.value })}
            className="rounded-md border border-zinc-300 bg-white px-3 py-2 text-sm dark:border-zinc-700 dark:bg-zinc-900"
            placeholder="demo-league"
          />
        </div>
        <button
          type="submit"
          className="rounded-md border border-zinc-300 bg-white px-4 py-2 text-sm dark:border-zinc-700 dark:bg-zinc-900"
        >
          Fetch
        </button>
      </form>

      {isFetching && (
        <div className="rounded-md border border-zinc-300 p-4 text-sm dark:border-zinc-700">
          Loading…
        </div>
      )}

      {error && (
        <div className="rounded-md border border-red-300 bg-red-50 p-4 text-sm text-red-700 dark:border-red-800 dark:bg-red-950/50 dark:text-red-400">
          {/* our apiClient formats a good message */}
          ⚠️ {error.message ?? "Request failed"}
        </div>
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
    <div className="rounded-md border border-zinc-300 p-4 text-sm dark:border-zinc-700">
      <div className="mb-2 font-semibold">{league.name}</div>
      <div className="opacity-80">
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
    </div>
  );
}

function RostersSection({
  provider,
  leagueId,
}: {
  provider: string;
  leagueId: string;
}) {
  const { data, isFetching, error, refetch } = useRostersQuery(
    provider,
    leagueId,
    true
  );

  return (
    <section className="space-y-3">
      <h3 className="font-semibold">Rosters</h3>
      {isFetching && <div className="text-sm opacity-70">Loading rosters…</div>}
      {error && (
        <div className="text-sm text-red-500">
          ⚠️ {error.message ?? "Failed to load rosters"}
        </div>
      )}
      {data && data.teams.length === 0 && (
        <div className="text-sm opacity-70">No teams.</div>
      )}
      {data && data.teams.length > 0 && (
        <div className="grid gap-3 md:grid-cols-2">
          {data.teams.map((t) => (
            <div
              key={t.team.teamId}
              className="rounded-md border border-zinc-300 p-3 text-sm dark:border-zinc-700"
            >
              <div className="font-semibold mb-1">
                {t.team.name}{" "}
                <span className="opacity-60">({t.team.owner})</span>
              </div>
              <ul className="opacity-90">
                {t.players.slice(0, 6).map((p) => (
                  <li key={p.playerId} className="flex justify-between">
                    <span>{p.fullName}</span>
                    <span className="opacity-70">
                      {p.position} · {p.nflTeam}
                    </span>
                  </li>
                ))}
                {t.players.length > 6 && (
                  <li className="opacity-60">
                    …and {t.players.length - 6} more
                  </li>
                )}
              </ul>
            </div>
          ))}
        </div>
      )}
    </section>
  );
}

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
    true
  );

  return (
    <section className="space-y-3">
      <h3 className="font-semibold">Waivers (latest)</h3>
      {isFetching && <div className="text-sm opacity-70">Loading waivers…</div>}
      {error && (
        <div className="text-sm text-red-500">
          ⚠️ {error.message ?? "Failed to load waivers"}
        </div>
      )}
      {data && data.length === 0 && (
        <div className="text-sm opacity-70">No waivers.</div>
      )}
      {data && data.length > 0 && (
        <div className="rounded-md border border-zinc-300 p-3 text-sm dark:border-zinc-700">
          <ul className="space-y-1">
            {data.slice(0, 20).map((w, i) => (
              <li key={i} className="flex justify-between">
                <span>
                  {w.player.fullName}{" "}
                  <span className="opacity-60">({w.player.position})</span>
                </span>
                <span className="opacity-70">
                  {w.status}
                  {w.addedByTeamName || w.addedByTeamId ? (
                    <>
                      {" "}
                      · {w.addedByTeamName ?? w.addedByTeamId}
                      {w.addedByTeamId ? ` (${w.addedByTeamId})` : ""}
                    </>
                  ) : null}
                  {typeof w.bidAmount === "number" ? ` · $${w.bidAmount}` : ""}
                </span>
              </li>
            ))}
          </ul>
        </div>
      )}
    </section>
  );
}
