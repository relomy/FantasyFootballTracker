import { NavLink } from "react-router-dom";
import { Activity, Search, Users } from "lucide-react";
import { cn } from "@/lib/utils";

const ITEMS = [
  { to: "/league", label: "My team", Icon: Users },
  { to: "/trending", label: "Market", Icon: Activity },
  { to: "/player", label: "Players", Icon: Search },
] as const;

export const focusRing =
  "focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-offset-2 focus-visible:ring-offset-background";

/** Primary destinations: an icon + label row on mobile, a vertical list in the sidebar. */
export default function PrimaryNav() {
  return (
    <nav aria-label="Primary">
      <ul className="flex gap-1 md:flex-col">
        {ITEMS.map(({ to, label, Icon }) => (
          <li key={to} className="flex-1 md:flex-none">
            <NavLink
              to={to}
              className={({ isActive }) =>
                cn(
                  "flex items-center justify-center gap-2 rounded-lg px-3 py-2 text-sm font-medium transition-colors md:justify-start",
                  focusRing,
                  isActive
                    ? "bg-secondary text-secondary-foreground"
                    : "text-muted-foreground hover:bg-muted hover:text-foreground",
                )
              }
            >
              <Icon aria-hidden="true" className="size-4 shrink-0" />
              {label}
            </NavLink>
          </li>
        ))}
      </ul>
    </nav>
  );
}
