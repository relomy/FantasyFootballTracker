// The dashed outline that marks something that couldn't be checked, failed or is stale.
import type { ComponentProps } from "react";
import { cn } from "@/lib/utils";

type Props = ComponentProps<"div"> & { as?: "div" | "p" };

export function CouldntCheck({ as: Box = "div", className, ...props }: Props) {
  return (
    <Box
      className={cn(
        "rounded-lg border border-dashed border-unchecked",
        className,
      )}
      {...props}
    />
  );
}
