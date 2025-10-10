import { useEffect, useState } from "react";
import ThemeToggle from "@/components/ThemeToggle";
import LeagueDemo from "../features/league/LeagueDemo";
import PlayerSearch from "@/features/player-search/PlayerSearch";

export default function App() {
  // mount-class to avoid FOUC
  const [ready, setReady] = useState(false);
  useEffect(() => setReady(true), []);

  if (!ready) return null;

  return (
    <div className="min-h-dvh bg-white text-zinc-900 dark:bg-zinc-950 dark:text-zinc-100">
      <header className="border-b border-zinc-200 dark:border-zinc-800">
        <div className="mx-auto max-w-6xl px-4 py-3 flex items-center justify-between">
          <h1 className="text-3xl font-bold text-primary mb-2">
            Fantasy Football Tracker
          </h1>
          <ThemeToggle />
        </div>
      </header>
      <main className="mx-auto max-w-6xl px-4 py-6">
        <p className="text-sm text-zinc-600 dark:text-zinc-400">
          Frontend scaffold is live. We’ll add pages next.
        </p>
        {/* Demo */}
        <div className="mt-6">
          <LeagueDemo />
        </div>
        <div className="mt-6">
          <PlayerSearch />
        </div>
      </main>
    </div>
  );
}
