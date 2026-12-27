import { NavLink } from "react-router-dom";
import { cn } from "@/lib/utils";

const ITEMS = [
  {
    to: "/",
    label: "Home",
    icon: <path d="M4 11l8-7 8 7v9h-5v-6H9v6H4z" />,
  },
  { to: "/league", label: "Teams", icon: <path d="M4 6h16M4 12h16M4 18h10" /> },
  {
    to: "/trending",
    label: "Market",
    icon: <path d="M3 17l6-6 4 4 8-9M15 6h6v6" />,
  },
  {
    to: "/player",
    label: "Players",
    icon: (
      <>
        <circle cx="11" cy="11" r="6.5" />
        <path d="M16 16l5 5" />
      </>
    ),
  },
];

/** Primary destinations: equal columns in the phone's bottom bar, a row in the top bar. */
export default function PrimaryNav() {
  return (
    <nav aria-label="Primary">
      <ul className="grid auto-cols-fr grid-flow-col md:flex md:gap-1.5">
        {ITEMS.map(({ to, label, icon }) => (
          <li key={to}>
            <NavLink
              to={to}
              end={to === "/"}
              className={({ isActive }) =>
                cn(
                  "flex flex-col items-center gap-1 rounded-xl text-[0.78125rem] font-medium md:flex-row md:gap-2.5 md:px-4 md:py-2.5 md:text-[0.96875rem]",
                  isActive
                    ? "text-heading md:bg-card"
                    : "text-muted-foreground hover:text-foreground",
                )
              }
            >
              <svg
                aria-hidden="true"
                viewBox="0 0 24 24"
                className="size-[1.4375rem] fill-none stroke-current stroke-[1.8]"
                strokeLinecap="round"
                strokeLinejoin="round"
              >
                {icon}
              </svg>
              {label}
            </NavLink>
          </li>
        ))}
      </ul>
    </nav>
  );
}
