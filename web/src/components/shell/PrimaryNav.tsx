import { NavLink } from "react-router-dom";
import { cn } from "@/lib/utils";

const ITEMS = [
  { to: "/league", label: "My team" },
  { to: "/trending", label: "Market" },
  { to: "/player", label: "Players" },
] as const;

export const focusRing =
  "focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring focus-visible:ring-offset-2 focus-visible:ring-offset-background";

/** Primary destinations: a 3-up row on mobile, a vertical list in the sidebar. */
export default function PrimaryNav() {
  return (
    <nav aria-label="Primary">
      <ul className="grid grid-cols-3 gap-1 md:grid-cols-1">
        {ITEMS.map((item) => (
          <li key={item.to}>
            <NavLink
              to={item.to}
              className={({ isActive }) =>
                cn(
                  "block rounded-md px-3 py-2 text-center text-sm font-medium transition-colors md:text-left",
                  focusRing,
                  isActive
                    ? "bg-accent text-primary"
                    : "text-muted-foreground hover:bg-muted hover:text-foreground",
                )
              }
            >
              {item.label}
            </NavLink>
          </li>
        ))}
      </ul>
    </nav>
  );
}
