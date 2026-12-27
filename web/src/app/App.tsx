import { Outlet } from "react-router-dom";
import ThemeToggle from "@/components/ThemeToggle";
import PrimaryNav from "@/components/shell/PrimaryNav";

// One bar for both sizes: stuck to the bottom of the screen on phones, at the top from `md` up.
// It is sticky, not fixed, so it takes its own room and the end of a page is never under it.
export default function App() {
  return (
    <div className="flex min-h-dvh flex-col bg-background text-foreground">
      <header className="sticky bottom-0 z-20 order-last border-t border-border bg-raised pt-[9px] pb-[max(1.25rem,env(safe-area-inset-bottom))] md:static md:order-none md:mx-auto md:w-full md:max-w-[1220px] md:border-t-0 md:bg-transparent md:px-6 md:py-0">
        <div className="md:flex md:items-center md:justify-between md:border-b md:border-border md:py-3">
          <PrimaryNav />
          {/* On phones a page places the theme menu itself. */}
          <ThemeToggle className="hidden md:block" />
        </div>
      </header>
      <main className="mx-auto w-full max-w-[1220px] flex-1 px-4 pt-3.5 pb-6 md:px-10 md:pt-8 md:pb-12">
        <Outlet />
      </main>
    </div>
  );
}
