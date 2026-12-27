import type { Said } from "@/lib/standings";

/** The sentence above a tab, with the team it opens on set apart. */
export function Summary({ said: { name, text } }: { said: Said }) {
  return (
    <p className="pt-4 pb-3 text-[0.9375rem] leading-relaxed text-muted-foreground">
      {name && <b className="font-semibold text-heading">{name}</b>}
      {text}
    </p>
  );
}
