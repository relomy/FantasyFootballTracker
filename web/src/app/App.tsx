import { Outlet } from "react-router-dom";
import ThemeToggle from "@/components/ThemeToggle";
import PrimaryNav from "@/components/shell/PrimaryNav";
import LeaguePills from "@/components/shell/LeaguePills";

// One responsive DOM: a top bar on mobile, a fixed sidebar from `md` up. A single
// set of landmarks/controls avoids duplicate navs hidden by CSS; the theme control
// sits beside the brand on mobile and drops to the bottom of the sidebar on desktop.
export default function App() {
  return (
    <div className="min-h-dvh bg-background text-foreground md:pl-60">
      <header className="grid min-w-0 grid-cols-[minmax(0,1fr)_auto] items-center gap-x-3 gap-y-2 border-b border-border bg-raised px-4 py-3 md:fixed md:inset-y-0 md:left-0 md:flex md:w-60 md:flex-col md:items-stretch md:gap-1 md:overflow-y-auto md:border-b-0 md:border-r md:p-4">
        <span className="flex min-w-0 items-center gap-2 text-base font-semibold tracking-tight md:mb-4">
          <span
            aria-hidden="true"
            className="inline-flex size-6 shrink-0 items-center justify-center rounded-md bg-primary text-xs text-primary-foreground"
          >
            F
          </span>
          <span className="truncate">Fantasy Tracker</span>
        </span>
        <div className="md:order-last md:mt-auto md:pt-4">
          <p className="mb-1.5 hidden px-1 text-[11px] font-semibold uppercase tracking-[0.08em] text-muted-foreground md:block">
            Theme
          </p>
          <ThemeToggle />
        </div>
        <div className="col-span-2 min-w-0 md:contents">
          <PrimaryNav />
          <LeaguePills />
        </div>
      </header>
      <main className="mx-auto max-w-6xl px-4 py-6 md:px-10 md:py-10">
        <Outlet />
      </main>
    </div>
  );
}
