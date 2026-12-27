import { useEffect, useState } from "react";
import { remoteImagesAllowed } from "@/lib/env";
import { isDefense, playerImage, type Pictured } from "@/lib/playerImage";
import { cn } from "@/lib/utils";

const initials = (name: string): string =>
  name
    .split(" ")
    .slice(0, 2)
    .map((word) => word.charAt(0))
    .join("");

/**
 * A player's headshot or a defense's logo, initials when there is none. Decorative, since the
 * name is always written beside it. The caller sizes it and owns the background.
 */
export function PlayerPhoto({
  player,
  className,
  onMissing,
}: {
  player: Pictured & { fullName: string };
  className?: string;
  /** Called when there is no image to show, or it fails to load. */
  onMissing?: () => void;
}) {
  const [failed, setFailed] = useState<string | null>(null);
  const src = remoteImagesAllowed() ? playerImage(player) : null;
  const shown = !!src && src !== failed;
  useEffect(() => {
    if (!shown) onMissing?.();
  }, [shown, onMissing]);
  return (
    <span
      className={cn(
        "relative block overflow-hidden font-bold text-heading",
        className,
      )}
    >
      {shown ? (
        <img
          src={src}
          alt=""
          loading="lazy"
          referrerPolicy="no-referrer"
          onError={() => setFailed(src)}
          className={cn(
            "absolute inset-0 size-full",
            isDefense(player.position)
              ? "object-contain p-[14%]"
              : "object-cover object-bottom",
          )}
        />
      ) : (
        <span
          aria-hidden="true"
          className="absolute inset-0 grid place-items-center"
        >
          {initials(player.fullName)}
        </span>
      )}
    </span>
  );
}
