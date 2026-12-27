import { CouldntCheck } from "@/components/CouldntCheck";
import { Button } from "@/components/ui/button";
import { providerName } from "@/lib/providerName";

/** A league that couldn't be read: says what is unknown, never shows an empty team. */
export function LeagueDown({
  provider,
  onRetry,
}: {
  provider: string;
  onRetry: () => void;
}) {
  return (
    <CouldntCheck role="alert" className="rounded-2xl p-4">
      <p className="text-[1.0625rem] font-semibold text-heading">
        Couldn't load this league from {providerName(provider)}
      </p>
      <p className="mt-1 text-[0.9375rem] leading-relaxed text-muted-foreground">
        We don't know who's on your team or who's injured until this works.
      </p>
      <Button
        variant="secondary"
        className="mt-3 h-11 rounded-full px-4 text-[0.9375rem] font-semibold"
        onClick={onRetry}
      >
        Try again
      </Button>
    </CouldntCheck>
  );
}
