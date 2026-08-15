import { useParams } from "react-router-dom";

export default function LeaguePage() {
  const { provider, leagueId } = useParams();

  return (
    <section>
      <h2 className="text-2xl font-semibold">League</h2>
      <p className="mt-2 text-sm text-zinc-600 dark:text-zinc-400">
        Placeholder League page for{" "}
        <code>
          {provider}/{leagueId}
        </code>
        . Standings and roster views land in a later ticket.
      </p>
    </section>
  );
}
