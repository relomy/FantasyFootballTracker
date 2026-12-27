const SUFFIX = /^(jr\.?|sr\.?|ii|iii|iv|v)$/i;

/** The surname, without a generational suffix; a defense goes by its nickname. */
export function shortName(fullName: string, position: string): string {
  const words = fullName.split(" ");
  while (words.length > 1 && SUFFIX.test(words.at(-1) ?? "")) words.pop();
  if (position === "DST" || position === "DEF") return words.at(-1) ?? fullName;
  return words.slice(1).join(" ") || fullName;
}
