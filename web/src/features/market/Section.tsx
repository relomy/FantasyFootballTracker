import { useId, type ReactNode } from "react";

/** A headed list; rows given `bleed` run to the screen's edges. */
export function Section({
  title,
  bleed,
  children,
}: {
  title: string;
  bleed?: boolean;
  children: ReactNode;
}) {
  const id = useId();
  return (
    <section aria-labelledby={id} className="mt-3">
      <h2 id={id} className="pt-2 pb-2.5 font-[650] text-foreground">
        {title}
      </h2>
      <div className={bleed ? "-mx-4" : undefined}>{children}</div>
    </section>
  );
}

/** Says why a heat list is empty. */
export function Empty({ children }: { children: ReactNode }) {
  return (
    <p className="border-t border-border px-4 py-[18px] text-muted-foreground">
      {children}
    </p>
  );
}
