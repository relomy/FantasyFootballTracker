import { useEffect, useState } from "react";
import { NavLink, Outlet } from "react-router-dom";
import ThemeToggle from "@/components/ThemeToggle";

const navLinkClass = ({ isActive }: { isActive: boolean }) =>
  [
    "text-sm font-medium transition-colors hover:text-primary",
    isActive ? "text-primary" : "text-zinc-600 dark:text-zinc-400",
  ].join(" ");

export default function App() {
  // mount-class to avoid FOUC
  const [ready, setReady] = useState(false);
  useEffect(() => setReady(true), []);

  if (!ready) return null;

  return (
    <div className="min-h-dvh bg-white text-zinc-900 dark:bg-zinc-950 dark:text-zinc-100">
      <header className="border-b border-zinc-200 dark:border-zinc-800">
        <div className="mx-auto max-w-6xl px-4 py-3 flex items-center justify-between">
          <div className="flex items-center gap-6">
            <span className="text-xl font-bold text-primary">
              Fantasy Football Tracker
            </span>
            <nav className="flex items-center gap-4">
              <NavLink to="/league" className={navLinkClass}>
                League
              </NavLink>
              <NavLink to="/player" className={navLinkClass}>
                Player
              </NavLink>
              <NavLink to="/trending" className={navLinkClass}>
                Trending
              </NavLink>
            </nav>
          </div>
          <ThemeToggle />
        </div>
      </header>
      <main className="mx-auto max-w-6xl px-4 py-6">
        <Outlet />
      </main>
    </div>
  );
}
