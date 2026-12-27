import { useId, type ReactNode } from "react";

/** One headed part of the player page. */
export function PageSection({
  title,
  children,
}: {
  title: string;
  children: ReactNode;
}) {
  const id = useId();
  return (
    <section aria-labelledby={id} className="px-4 pt-6">
      <h3
        id={id}
        className="pb-2 text-[16.5px] font-[650] [font-stretch:80%] text-heading"
      >
        {title}
      </h3>
      {children}
    </section>
  );
}
