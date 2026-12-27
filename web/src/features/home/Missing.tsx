/** The dashed line that stands where something couldn't be read. */
export function Missing({ said }: { said: string }) {
  return (
    <p className="mx-4 my-3 rounded-md border border-dashed border-unchecked p-3 text-sm text-muted-foreground">
      {said}
    </p>
  );
}
