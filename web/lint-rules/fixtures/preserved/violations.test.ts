// The same code as violations.ts, as a test file: casts are allowed here, the rest is not.
type Entry = { ownedByMe: boolean };

export const readsOwnedByMe = (entry: Entry): boolean => entry.ownedByMe;
export const assertsNonNull = (text?: string): number => text!.length;
export const casts = (value: unknown): string => value as string;
