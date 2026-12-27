import { useState } from "react";
import { useSearchParams } from "react-router-dom";
import { CouldntCheck } from "@/components/CouldntCheck";
import { PlayerPage } from "./PlayerPage";
import { SearchBody } from "./SearchBody";
import { SearchBox } from "./SearchBox";
import { useLeagueContext } from "./useLeagueContext";
import { useRecents } from "./useRecents";
import { useReturnScroll } from "./useReturnScroll";
import { useSuggestions } from "./useSuggestions";

/** Search text mirrored to the `q` URL param; the open player lives in `playerId`. */
function useSearchText() {
  const [params, setParams] = useSearchParams();
  const [text, setText] = useState(params.get("q") ?? "");
  const change = (v: string) => {
    setText(v);
    setParams(
      (prev) => {
        const next = new URLSearchParams(prev);
        if (v) next.set("q", v);
        else next.delete("q");
        return next;
      },
      { replace: true },
    );
  };
  const selectedId = params.get("playerId");
  return { text, change, selectedId };
}

export default function PlayerSearch() {
  const { text, change, selectedId } = useSearchText();
  const context = useLeagueContext();
  const { leagues, meta, failed: leaguesFailed } = context;
  const { recents, open, clear } = useRecents(selectedId);

  const found = useSuggestions(text);
  const scroll = useReturnScroll(selectedId !== null);

  // Phones show the list or the player; desktop shows both, side by side.
  return (
    <section className="mx-auto grid max-w-[1140px] grid-cols-[minmax(0,1fr)] items-start gap-6 lg:grid-cols-[minmax(0,1fr)_minmax(0,1.05fr)] lg:gap-12">
      <div className={`min-w-0 ${selectedId ? "hidden lg:block" : ""}`}>
        <h1 className="type-title">Players</h1>
        <div onClickCapture={scroll.keep} className="mt-4">
          <SearchBox value={text} onChange={change} />
          {leaguesFailed && (
            <CouldntCheck
              role="alert"
              className="mt-4 px-4 py-3 text-sm text-foreground"
            >
              Couldn't load your leagues.
            </CouldntCheck>
          )}
          <div className="pt-5">
            <SearchBody
              text={text}
              {...found}
              selectedId={selectedId}
              leagues={leagues}
              recents={recents}
              onOpen={open}
              onClearRecents={clear}
            />
          </div>
        </div>
      </div>
      {selectedId ? (
        <div className="min-w-0">
          <PlayerPage
            key={selectedId}
            playerId={selectedId}
            query={text}
            leagues={leagues}
            leaguesPending={context.pending}
            leaguesFailed={leaguesFailed}
            meta={meta}
          />
        </div>
      ) : (
        <p className="hidden pt-11 text-muted-foreground lg:block">
          Choose a player to see them here.
        </p>
      )}
    </section>
  );
}
