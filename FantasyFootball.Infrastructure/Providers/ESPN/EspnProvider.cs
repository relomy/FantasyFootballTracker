using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Globalization;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Application.Players;
using FantasyFootball.Infrastructure.Caching;
using FantasyFootball.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Providers.Espn;

public sealed class EspnProvider(
    IEspnClient client,
    EspnLeagueMetadata metadata, // team and owner names and lineup slot counts, cached
    IOptions<EspnOptions> options,
    IEspnPlayerMapper mapper, // owns the ESPN reference -> internal player protocol
    EspnActivityCache activityCache, // the process-wide Recent activity memory
    EspnMatchupReader matchups, // finds the viewer's opponent in the current matchup period
    EspnDefenseRankReader defenseRanks, // this week's opponents and their ranks by position
    EspnPlayoffReader playoffs, // the one read behind the playoff bracket
    ILogger<EspnProvider> logger
) : IFantasyProvider
{
    private readonly EspnOptions _opts = options.Value;
    private readonly EspnTransactions _transactions = new(
        client,
        metadata,
        options,
        mapper,
        activityCache,
        logger
    );

    // -------- metrics --------
    // The per-player mapping counters live behind the mapper seam. The provider owns only the
    // per-caller de-dup rule, so duplicates.suppressed stays here.
    private static readonly Meter Meter = new("FantasyFootball.Espn", "1.0.0");
    private static readonly Counter<long> DuplicatesSuppressed = Meter.CreateCounter<long>(
        "mapping.duplicates.suppressed"
    );

    public Task<DefenseRanks> GetDefenseRanksAsync(
        string leagueId,
        CancellationToken ct = default
    ) => defenseRanks.GetAsync(_opts.Season, leagueId, ct);

    public async Task<MatchupDto> GetMatchupAsync(
        string leagueId,
        string teamId,
        CancellationToken ct = default
    )
    {
        var pairing = await matchups.ReadPairingAsync(leagueId, teamId, ct).ConfigureAwait(false);
        if (pairing.OpponentTeamId is not { } opponentId)
            return MatchupDto.None(pairing.Period);

        var rosters = await GetRostersAsync(leagueId, ct).ConfigureAwait(false);
        var opponent = rosters.Teams.FirstOrDefault(t =>
            t.Team.TeamId == opponentId.ToString(CultureInfo.InvariantCulture)
        );
        return opponent is null
            ? MatchupDto.None(pairing.Period)
            : MatchupDto.Paired(
                pairing.Period,
                new TeamDto(opponent.Team.TeamId, opponent.Team.Name, opponent.Team.Owner),
                opponent.Players.Where(p => p.Slot == RosterSlot.Starter).ToList(),
                pairing.Scores
            );
    }

    public async Task<PlayoffsDto> GetPlayoffsAsync(string leagueId, CancellationToken ct = default)
    {
        try
        {
            var season = await ReadTimeout
                .AsFailureAsync(
                    () => playoffs.ReadAsync(_opts.Season, leagueId, ct),
                    "ESPN playoffs",
                    ct
                )
                .ConfigureAwait(false);
            return new PlayoffsDto(
                season is null ? null : EspnPlayoffBracketMapper.Bracket(season)
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "ESPN playoffs read failed for {LeagueId}", leagueId);
            throw new ProviderUnavailableException(
                $"ESPN playoffs for league {leagueId} could not be loaded.",
                ex
            );
        }
    }

    public async Task<LeagueDto?> GetLeagueAsync(string leagueId, CancellationToken ct = default)
    {
        EspnLeague? raw = null;
        try
        {
            raw = await client.GetLeagueAsync(_opts.Season, leagueId, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "ESPN GetLeagueAsync failed for {LeagueId}", leagueId);
        }

        return new LeagueDto(
            LeagueId: leagueId,
            Name: raw?.Name ?? $"ESPN {leagueId}",
            Season: raw?.SeasonId ?? _opts.Season,
            Platform: "espn",
            Sport: "nfl"
        );
    }

    // The slot counts come from the mSettings payload EspnLeagueMetadata already loaded and
    // caches, so reading them after the rosters costs no extra request.
    public async Task<IReadOnlySet<string>?> GetLineupPositionsAsync(
        string leagueId,
        CancellationToken ct = default
    )
    {
        var league = await metadata.GetAsync(_opts.Season, leagueId, ct).ConfigureAwait(false);
        return DecodeLineup(league);
    }

    // Decided positions each ESPN lineup slot id can start. Ids per cwendt94/espn-api's
    // POSITION_MAP; OP starts QB/RB/WR/TE per ffmwr's ESPN mapping. Bench, IR, IDP, P and HC
    // slots start none of them. TQB, ER, Rookie and any unlisted id are left out, so a lineup
    // that uses one is unknown rather than guessed.
    private static readonly Dictionary<int, string[]> SlotEligibility = new()
    {
        [0] = ["QB"],
        [2] = ["RB"],
        [3] = ["RB", "WR"],
        [4] = ["WR"],
        [5] = ["WR", "TE"],
        [6] = ["TE"],
        [7] = ["QB", "RB", "WR", "TE"],
        [8] = [],
        [9] = [],
        [10] = [],
        [11] = [],
        [12] = [],
        [13] = [],
        [14] = [],
        [15] = [],
        [16] = ["DEF"],
        [17] = ["K"],
        [18] = [],
        [19] = [],
        [20] = [],
        [21] = [],
        [23] = ["RB", "WR", "TE"],
    };

    private static IReadOnlySet<string>? DecodeLineup(EspnLeagueView league)
    {
        if (league.LineupSlotCounts is not { } slotCounts)
            return null;

        var used = new List<int>();
        foreach (var (slot, count) in slotCounts)
        {
            if (count <= 0)
                continue;
            if (!int.TryParse(slot, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
                return null;
            used.Add(id);
        }
        return LineupPositions.FromSlots(used, SlotEligibility);
    }

    public async Task<RosterDto> GetRostersAsync(string leagueId, CancellationToken ct = default)
    {
        IReadOnlyList<EspnTeamRoster> teams;
        try
        {
            var league = await metadata.GetAsync(_opts.Season, leagueId, ct).ConfigureAwait(false);
            teams = await client
                .GetRostersAsync(_opts.Season, leagueId, league, ct)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A failed fetch must never read as a loaded-but-empty league (docs/adr/0004).
            logger.LogWarning(ex, "ESPN GetRostersAsync failed for {LeagueId}", leagueId);
            throw new ProviderUnavailableException(
                $"ESPN rosters for league {leagueId} could not be loaded.",
                ex
            );
        }

        var mappedTeams = new List<TeamWithPlayersDto>(teams.Count);
        int leagueUnmappedRemainder = 0; // references dropped across all teams (see RosterDto)

        foreach (var t in teams)
        {
            var seenInternalIds = new HashSet<string>(StringComparer.Ordinal);
            var players = new List<PlayerDto>(t.Players.Count);

            // ---- per-team summary counters ----
            int totalPlayers = t.Players.Count;
            int crosswalkMapped = 0;
            int fallbackMapped = 0;
            int duplicatesSuppressedLocal = 0;
            int unmapped = 0;
            int learned = 0;

            foreach (var p in t.Players)
            {
                var mapping = await mapper
                    .Map(new EspnPlayerRef(p.EspnId, p.FullName, p.Position, p.ProTeam), ct)
                    .ConfigureAwait(false);

                switch (mapping.Outcome)
                {
                    case EspnMappingOutcome.CrosswalkHit:
                        crosswalkMapped++;
                        break;
                    case EspnMappingOutcome.FallbackHit:
                        fallbackMapped++;
                        if (mapping.Learned)
                            learned++;
                        break;
                }

                var dto = mapping.Player;
                if (dto is not null)
                {
                    dto = dto with { Slot = EspnLineupSlots.ToRosterSlot(p.LineupSlotId) };
                    if (seenInternalIds.Add(dto.PlayerId))
                    {
                        players.Add(dto);
                    }
                    else
                    {
                        // Duplicate internal id within the same team payload.
                        DuplicatesSuppressed.Add(
                            1,
                            new TagList
                            {
                                { "leagueId", leagueId },
                                { "teamId", t.TeamId ?? string.Empty },
                                { "pos", p.Position ?? "UNK" },
                                { "team", p.ProTeam ?? "FA" },
                            }
                        );
                        duplicatesSuppressedLocal++;
                    }
                }
                else
                {
                    // FallbackMiss or Unmapped — no player to add.
                    unmapped++;
                }
            }

            var teamDto = new TeamDto(
                TeamId: t.TeamId ?? string.Empty,
                Name: string.IsNullOrWhiteSpace(t.TeamName)
                    ? $"Team {t.TeamId ?? "?"}"
                    : t.TeamName,
                Owner: t.Owner ?? string.Empty
            )
            {
                // Surface the team's owner SWIDs as its owner identity tokens; matching against the
                // caller's Espn.Swid happens in the ownership service, never here.
                OwnerIdentityTokens = t.OwnerSwids,
                Wins = t.Wins,
                Losses = t.Losses,
                Ties = t.Ties,
                PointsFor = t.PointsFor,
            };

            mappedTeams.Add(new TeamWithPlayersDto(teamDto, players));
            leagueUnmappedRemainder += unmapped;

            // ---- one-line per-team summary ----
            // Example: ESPN team t1 (Alpha): total=15 mapped=13 (crosswalk=10, fallback=3, learned=2) dup=1 unmapped=2
            logger.LogInformation(
                "ESPN team {TeamId} ({TeamName}): total={Total} mapped={Mapped} (crosswalk={Crosswalk}, fallback={Fallback}, learned={Learned}) dup={Dup} unmapped={Unmapped}",
                t.TeamId,
                string.IsNullOrWhiteSpace(t.TeamName) ? "(unnamed)" : t.TeamName,
                totalPlayers,
                crosswalkMapped + fallbackMapped,
                crosswalkMapped,
                fallbackMapped,
                learned,
                duplicatesSuppressedLocal,
                unmapped
            );
        }

        return new RosterDto(
            LeagueId: leagueId,
            Teams: mappedTeams,
            UnmappedRemainder: leagueUnmappedRemainder
        );
    }

    public Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(
        string leagueId,
        int? week = null,
        CancellationToken ct = default
    ) => _transactions.GetWaiversAsync(leagueId, week, ct);

    public Task<IReadOnlyList<ActivityEntryDto>> GetActivityAsync(
        string leagueId,
        int weeks = 2,
        CancellationToken ct = default
    ) => _transactions.GetActivityAsync(leagueId, weeks, ct);
}
