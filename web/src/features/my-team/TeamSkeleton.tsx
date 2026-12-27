import { sectionHeading } from "./sectionHeading";

const Block = ({ className }: { className: string }) => (
  <div aria-hidden="true" className={`rounded-lg bg-card ${className}`} />
);

/** The team list's shape while the rosters are read. */
export function TeamSkeleton() {
  return (
    <div className="-mx-4 grid items-start gap-6 md:mx-0 lg:grid-cols-2 lg:gap-x-12">
      <p role="status" className="sr-only">
        Loading your team
      </p>
      <div>
        <p className={`px-4 pb-2.5 md:px-0 ${sectionHeading}`}>
          Checking your lineup…
        </p>
        <Block className="mx-3 h-[104px] rounded-2xl md:mx-0" />
      </div>
      <div aria-hidden="true">
        <p className={`px-4 pb-2.5 ${sectionHeading}`}>Your team</p>
        {["QB", "RB", "WR", "TE"].map((position) => (
          <div
            key={position}
            className="grid grid-cols-[38px_minmax(0,1fr)] gap-x-1 border-t border-border px-4 pt-2 pb-1"
          >
            <span className="pt-3 text-sm font-semibold text-muted-foreground">
              {position}
            </span>
            <div className="grid grid-cols-2 gap-x-1.5 py-1.5">
              <Block className="h-[34px] w-[90%]" />
              <Block className="h-[34px] w-[76%]" />
            </div>
            <Block className="col-start-2 mt-1.5 mb-3 h-4 w-[94%]" />
          </div>
        ))}
      </div>
    </div>
  );
}
