// A player's details: each league's state, what the experts say, who to drop and where to add.
// Takes no view of the screen it sits on; the caller places it and supplies the states.
import { ExternalLink } from "lucide-react";
import { useId, type ReactNode } from "react";
import { Link } from "react-router-dom";
import type { Standing } from "@/features/standing/useStandings";
import { otherPanelOf, panelOf } from "@/lib/expertPanels";
import { compact, playerLink } from "@/lib/format";
import { injuryOf } from "@/lib/injury";
import { addPlayersLink } from "@/lib/leagueLinks";
import type { LabelledLeague } from "@/lib/leagueMeta";
import { isAvailable } from "@/lib/ownershipStates";
import { providerName } from "@/lib/providerName";
import { leagueStatus } from "./leagueStatus";
import type { ExpertPanel } from "@/types/dtos";
import { useDropHint, type LeagueDropHint } from "./useDropHint";
import { useExpertRanks } from "./useExpertRanks";

export type DetailsLeague = LabelledLeague & Standing;

export type DetailsPlayer = {
  /** Absent for an Unmatched player: no league rows, links or player page. */
  playerId?: string;
  fullName: string;
  position: string;
  nflTeam: string;
  age?: number | null;
  injuryStatus?: string | null;
};

type Props = {
  player: DetailsPlayer;
  leagues: DetailsLeague[];
  /** Rows under the leagues; one with nothing to say is left out. */
  faab?: string;
  /** The Expert panel whose ranks are already on screen; "Also" gives the other one's. */
  panel?: ExpertPanel;
  note?: string;
  /** The Expert panel's own page about the player. */
  page?: { href: string; label: string };
};

const addable = (l: DetailsLeague) => !!l.state && isAvailable(l.state.state);

function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <>
      <dt className="font-semibold text-foreground">{label}</dt>
      <dd className="min-w-0">{children}</dd>
    </>
  );
}

const STILL = {
  yes: " Still ranked.",
  no: "",
  unchecked: " Couldn't check whether the experts still rank them.",
};

function hintText(hint: LeagueDropHint): string | null {
  if (hint.state === "none") return null;
  if (hint.state === "unchecked") return "couldn't check who to drop";
  const when = hint.week ? "this week" : "in 24h";
  const said = `could drop ${hint.player.fullName} (dropped ${compact(hint.count)} ${when})`;
  return hint.stillRanked === "no"
    ? said
    : `${said}.${STILL[hint.stillRanked]}`;
}

// Mounted only where the player can be added, so nothing is read for one who can't.
function ToFit({ league: { meta, league } }: { league: DetailsLeague }) {
  const hint = useDropHint(league);
  const text = hint && hintText(hint);
  return text ? <Row label="To fit">{`${meta.code}: ${text}`}</Row> : null;
}

// The other panel's own rank, never merged with the one on screen.
function Also({
  panel,
  player,
}: {
  panel: ExpertPanel;
  player: DetailsPlayer;
}) {
  const other = otherPanelOf(panel);
  const rank = useExpertRanks(player)[other];
  const { label } = panelOf(other);
  if (rank.state === "ranked")
    return <Row label="Also">{`${label} ${rank.rank}`}</Row>;
  return rank.state === "unchecked" ? (
    <Row label="Also">{`Couldn't check ${label}`}</Row>
  ) : null;
}

function Buttons({ leagues }: { leagues: DetailsLeague[] }) {
  return (
    <div className="mt-3 flex flex-wrap gap-2">
      {leagues.map(({ key, meta, league }) => (
        <a
          key={key}
          href={addPlayersLink(league)}
          target="_blank"
          rel="noreferrer"
          className="inline-flex min-h-11 items-center gap-1.5 rounded-full bg-secondary px-3.5 text-[14.5px] font-semibold whitespace-nowrap text-secondary-foreground"
        >
          {`${meta.code} on ${providerName(league.provider)}`}
          <ExternalLink aria-hidden="true" className="size-[13px]" />
        </a>
      ))}
    </div>
  );
}

function Heading({ player, id }: { player: DetailsPlayer; id: string }) {
  const { playerId, fullName, position, nflTeam, age } = player;
  const injury = injuryOf(player.injuryStatus);
  return (
    <>
      <h3 className="text-[19px] leading-snug font-bold text-heading">
        <span id={id} className="mr-1.5">
          {playerId ? (
            <Link to={playerLink(playerId)}>{fullName}</Link>
          ) : (
            fullName
          )}
        </span>
        <span className="text-sm font-medium text-muted-foreground">
          {`${position} ${nflTeam}${age ? `, age ${age}` : ""}`}
        </span>
      </h3>
      {injury && (
        <p
          className={
            injury.severity === "serious" ? "text-cant-play" : "text-wait"
          }
        >
          {injury.label}
        </p>
      )}
    </>
  );
}

export function PlayerDetailsCard(props: Props) {
  const { player, faab, panel, note, page } = props;
  const nameId = useId();
  const leagues = player.playerId ? props.leagues : [];
  const open = leagues.filter(addable);
  return (
    <div
      role="group"
      aria-labelledby={nameId}
      className="rounded-[10px] bg-card px-3.5 py-3 text-[14.5px] text-muted-foreground lg:p-5 lg:text-[15px]"
    >
      <Heading player={player} id={nameId} />
      {!player.playerId && (
        <p className="mt-2">We couldn't match this player to your leagues</p>
      )}
      <dl className="mt-2 grid grid-cols-[auto_minmax(0,1fr)] gap-x-3.5 gap-y-[3px]">
        {leagues.map((l) => (
          <Row key={l.key} label={l.meta.code}>
            {leagueStatus(l.state, l.mineUnchecked)}
          </Row>
        ))}
        {faab && <Row label="FAAB">{faab}</Row>}
        {panel && <Also panel={panel} player={player} />}
        {open.map((l) => (
          <ToFit key={l.key} league={l} />
        ))}
      </dl>
      {open.length > 0 && <Buttons leagues={open} />}
      {note && <p className="mt-2.5 leading-normal text-foreground">{note}</p>}
      {page && (
        <a
          href={page.href}
          target="_blank"
          rel="noreferrer"
          className="mt-1 inline-flex min-h-11 items-center gap-1.5 text-[13.5px] underline"
        >
          {page.label}
          <ExternalLink aria-hidden="true" className="size-3" />
        </a>
      )}
    </div>
  );
}
