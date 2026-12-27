/** Position badge; the text is the whole signal, so it has no colour of its own. */
export function PositionPill({ position }: { position: string }) {
  return (
    <span className="inline-flex items-center rounded bg-muted px-1.5 py-0.5 text-[11px] font-semibold text-foreground">
      {position}
    </span>
  );
}
