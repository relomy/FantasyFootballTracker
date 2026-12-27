import { useLayoutEffect, useRef } from "react";
import { useMediaQuery } from "@/hooks/useMediaQuery";

/**
 * On a phone the player page takes the list's place: it starts at the top, and closing it returns
 * the list to where it was. `keep` is called as a player is picked from the list.
 */
export function useReturnScroll(open: boolean) {
  const sideBySide = useMediaQuery("(min-width: 1024px)");
  const place = useRef(0);
  const was = useRef(open);
  useLayoutEffect(() => {
    if (was.current === open) return;
    was.current = open;
    if (!sideBySide) window.scrollTo(0, open ? 0 : place.current);
  }, [open, sideBySide]);
  return {
    keep: () => {
      place.current = window.scrollY;
    },
  };
}
