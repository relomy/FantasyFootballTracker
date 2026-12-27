/** Says how many a cut list leaves out; nothing when it shows them all. */
export function CapNote({ shown, total }: { shown: number; total: number }) {
  if (total <= shown) return null;
  return (
    <p className="border-t border-border px-4 pt-2 text-sm text-muted-foreground">
      Top {shown} of {total}
    </p>
  );
}
