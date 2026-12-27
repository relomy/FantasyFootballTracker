/**
 * Link state for a player picked from the list. Their page's way back then goes through history,
 * so it and the browser's Back agree.
 */
export const FROM_LIST = { fromList: true };

export const isFromList = (state: unknown): boolean =>
  typeof state === "object" && state !== null && "fromList" in state;
