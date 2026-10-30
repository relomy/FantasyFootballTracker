import { Outlet } from "react-router-dom";
import ThemeToggle from "@/components/ThemeToggle";
import PrimaryNav from "@/components/shell/PrimaryNav";
import LeaguePills from "@/components/shell/LeaguePills";

// One responsive DOM: a top bar on mobile, a fixed sidebar from `md` up. A single
// set of landmarks/controls avoids duplicate navs hidden by CSS.
export default function App() {
  return (
    <div className="min-h-dvh bg-background text-foreground md:pl-60">
      <header className="flex min-w-0 flex-col gap-3 border-b border-border bg-card px-4 py-3 md:fixed md:inset-y-0 md:left-0 md:w-60 md:overflow-y-auto md:border-b-0 md:border-r md:py-5">
        <div className="flex items-center justify-between gap-3 md:flex-col md:items-start">
          <span className="min-w-0 truncate text-lg font-bold text-primary">
            Fantasy Football Tracker
          </span>
          <ThemeToggle />
        </div>
        <PrimaryNav />
        <LeaguePills />
      </header>
      <main className="mx-auto max-w-6xl px-4 py-6">
        <Outlet />
      </main>
    </div>
  );
}
