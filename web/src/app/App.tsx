import { NavLink, Outlet } from "react-router-dom";
import ThemeToggle from "@/components/ThemeToggle";

const navLinkClass = ({ isActive }: { isActive: boolean }) =>
  [
    "text-sm font-medium transition-colors hover:text-primary",
    "rounded-sm px-1 py-1 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-offset-2 focus-visible:ring-offset-background",
    isActive ? "text-primary" : "text-muted-foreground",
  ].join(" ");

export default function App() {
  return (
    <div className="min-h-dvh bg-background text-foreground">
      <header className="border-b border-border">
        <div className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-3 px-4 py-3">
          <div className="flex flex-wrap items-center gap-x-6 gap-y-2">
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
