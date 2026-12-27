/** Whether the team on the page is the Viewing-as team or one being looked at. */
export type Whose = "yours" | "theirs";

export const POSSESSIVE: Record<Whose, string> = {
  yours: "your",
  theirs: "their",
};
