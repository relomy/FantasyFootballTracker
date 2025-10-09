import { useEffect, useMemo, useState } from "react";
import { getLeague } from "@/lib/apiClient";
import type { League } from "@/types/dtos";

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

  const [data, setData] = useState<League | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  // Persist form
  useEffect(() => {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(form));
  }, [form]);

  // Fetch on submit
  const doFetch = async () => {
    setLoading(true);
    setError(null);
    setData(null);
    const ac = new AbortController();
    try {
      const league = await getLeague(form.provider, form.leagueId, ac.signal);
      setData(league);
    } catch (e: any) {
      let msg = "Something went wrong.";

      const p = e?.problem;
      if (p) {
        const title =
          p.title || (e.status === 404 ? "Not Found" : "Unexpected error");
        const detail = p.detail ? ` — ${p.detail}` : "";
        const trace = p.traceId ? ` (trace ID: ${p.traceId})` : "";
        msg = `${title}${detail}${trace}`;
      } else if (e?.message) {
        msg = e.message;
      }

      setError(msg);
    } finally {
      setLoading(false);
    }
  };

  // Render
  return (
    <section className="space-y-4">
      <h2 className="text-lg font-semibold">League Demo</h2>

      <form
        onSubmit={(e) => {
          e.preventDefault();
          void doFetch();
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

      {loading && (
        <div className="rounded-md border border-zinc-300 p-4 text-sm dark:border-zinc-700">
          Loading…
        </div>
      )}

      {error && (
        <div className="rounded-md border border-red-300 bg-red-50 p-4 text-sm text-red-700 dark:border-red-800 dark:bg-red-950/50 dark:text-red-400">
          ⚠️ {error}
        </div>
      )}

      {data && (
        <div className="rounded-md border border-zinc-300 p-4 text-sm dark:border-zinc-700">
          <div className="mb-2 font-semibold">{data.name}</div>
          <div className="opacity-80">
            <div>
              <span className="opacity-70">LeagueId:</span> {data.leagueId}
            </div>
            <div>
              <span className="opacity-70">Season:</span> {data.season}
            </div>
            <div>
              <span className="opacity-70">Platform:</span> {data.platform}
            </div>
            <div>
              <span className="opacity-70">Sport:</span> {data.sport}
            </div>
          </div>
        </div>
      )}
    </section>
  );
}
