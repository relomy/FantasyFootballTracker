using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Globalization;
using FantasyFootball.Application.Abstractions;
using FantasyFootball.Application.Dtos;
using FantasyFootball.Application.Errors;
using FantasyFootball.Application.Ownership;
using FantasyFootball.Infrastructure.Caching;
using FantasyFootball.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FantasyFootball.Infrastructure.Providers.Espn;

public sealed partial class EspnProvider(
    IEspnClient client,
    IOptions<EspnOptions> options,
    IEspnPlayerMapper mapper, // owns the ESPN reference -> internal player protocol
    EspnActivityCache activityCache, // the process-wide Recent activity memory
    EspnMatchupReader matchups, // finds the viewer's opponent in the current matchup period
    ILogger<EspnProvider> logger
) : IFantasyProvider
{
    private readonly EspnOptions _opts = options.Value;

    // -------- metrics --------
    // The per-player mapping counters live behind the mapper seam. The provider owns only the
    // per-caller de-dup rule, so duplicates.suppressed stays here.
    private static readonly Meter Meter = new("FantasyFootball.Espn", "1.0.0");
    private static readonly Counter<long> DuplicatesSuppressed = Meter.CreateCounter<long>(
        "mapping.duplicates.suppressed"
    );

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
                opponent.Players.Where(p => p.Slot == RosterSlot.Starter).ToList()
            );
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

    // The slot counts come from the mSettings payload GetRostersAsync already loaded and the
    // client caches, so reading them after the rosters costs no extra request.
    public async Task<IReadOnlySet<string>?> GetLineupPositionsAsync(
        string leagueId,
        CancellationToken ct = default
    )
    {
        var site = await client
            .GetLeagueWebsiteAsync(_opts.Season, leagueId, ct)
            .ConfigureAwait(false);
        return DecodeLineup(site);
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

    private static IReadOnlySet<string>? DecodeLineup(EspnLeagueWebsite? site)
    {
        if (site?.LineupSlotCounts is not { } slotCounts)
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
            teams = await client.GetRostersAsync(_opts.Season, leagueId, ct).ConfigureAwait(false);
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

    public async Task<IReadOnlyList<WaiverEntryDto>> GetWaiversAsync(
        string leagueId,
        int? week = null,
        CancellationToken ct = default
    )
    {
        var txns = await FetchWaiverTransactionsAsync(leagueId, week, ct).ConfigureAwait(false);

        var site = await FetchLeagueWebsiteSafeAsync(leagueId, ct).ConfigureAwait(false);
        var teamMeta = BuildTeamMetaLookup(site);

        // We only care about WAIVER and FREEAGENT (ignore ROSTER, TRADE_*, etc.)
        var waiverLikeTransactions = txns.Where(t =>
            string.Equals(t.Type, "WAIVER", StringComparison.OrdinalIgnoreCase)
            || string.Equals(t.Type, "FREEAGENT", StringComparison.OrdinalIgnoreCase)
        );

        var result = new List<WaiverEntryDto>();
        foreach (var transaction in waiverLikeTransactions)
        {
            result.Add(
                await BuildWaiverEntryAsync(transaction, teamMeta, ct).ConfigureAwait(false)
            );
        }

        return result;
    }

    private Task<List<EspnTransaction>> FetchWaiverTransactionsAsync(
        string leagueId,
        int? week,
        CancellationToken ct
    ) =>
        // scoringPeriodId is ESPN's native (playoff-inclusive) week numbering; it is
        // intentionally passed through unmapped rather than remapped to a unified
        // cross-provider "week" concept (see issue #15).
        ReadTransactionsAsync(
            leagueId,
            () =>
                week is int requestedWeek
                    ? client.GetWaiversAsync(_opts.Season, leagueId, requestedWeek, ct)
                    : GetAllSeasonWaiversAsync(leagueId, ct),
            ct
        );

    // The one place an ESPN transactions read becomes a failure: it never reads as "no moves"
    // (docs/adr/0004), and an unrequested cancellation is a timeout, not a cancellation.
    private async Task<T> ReadTransactionsAsync<T>(
        string leagueId,
        Func<Task<T>> read,
        CancellationToken ct
    )
    {
        try
        {
            return await ReadTimeout
                .AsFailureAsync(read, "ESPN transactions", ct)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "ESPN GetTransactionsAsync failed for {LeagueId}", leagueId);
            throw new ProviderUnavailableException(
                $"ESPN transactions for league {leagueId} could not be loaded.",
                ex
            );
        }
    }

    private async Task<EspnLeagueWebsite?> FetchLeagueWebsiteSafeAsync(
        string leagueId,
        CancellationToken ct
    )
    {
        try
        {
            return await client
                .GetLeagueWebsiteAsync(_opts.Season, leagueId, ct)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(
                ex,
                "ESPN GetLeagueWebsiteAsync (waivers meta) failed for {LeagueId}",
                leagueId
            );
            return null;
        }
    }

    private static Dictionary<string, EspnMember> BuildMemberLookup(EspnLeagueWebsite? site)
    {
        var swidToMember = new Dictionary<string, EspnMember>(StringComparer.OrdinalIgnoreCase);
        foreach (var member in site?.Members ?? Array.Empty<EspnMember>())
        {
            if (member.Id is { } id && !string.IsNullOrWhiteSpace(id))
            {
                swidToMember.TryAdd(id, member);
            }
        }

        return swidToMember;
    }

    private static Dictionary<int, EspnTeamMeta> BuildTeamMetaLookup(EspnLeagueWebsite? site)
    {
        var swidToMember = BuildMemberLookup(site);

        return (site?.Teams ?? Array.Empty<EspnTeamStub>()).ToDictionary(
            t => t.Id, // int key this time
            t =>
            {
                var abbrev = string.IsNullOrWhiteSpace(t.Abbrev) ? $"Team {t.Id}" : t.Abbrev;
                var firstOwnerSwid = (t.Owners ?? Array.Empty<string>()).FirstOrDefault();
                string? ownerName = null;

                if (
                    !string.IsNullOrWhiteSpace(firstOwnerSwid)
                    && swidToMember.TryGetValue(firstOwnerSwid, out var mem)
                )
                {
                    ownerName = !string.IsNullOrWhiteSpace(mem.LastName)
                        ? $"{mem.FirstName} {mem.LastName}"
                        : mem.DisplayName;
                }

                return new EspnTeamMeta(abbrev, firstOwnerSwid, ownerName);
            }
        );
    }

    // --- Normalize ESPN → our status ---
    private static string NormalizeStatus(EspnTransaction t)
    {
        if (string.Equals(t.Status, "EXECUTED", StringComparison.OrdinalIgnoreCase))
            return "claimed";

        // Any ESPN failure code starts with "FAILED_"
        if (t.Status?.StartsWith("FAILED_", StringComparison.OrdinalIgnoreCase) == true)
            return "failed";

        // default fallback (covers IsPending == true and unknown states alike)
        return "pending";
    }

    private async Task<WaiverEntryDto> BuildWaiverEntryAsync(
        EspnTransaction transaction,
        Dictionary<int, EspnTeamMeta> teamMeta,
        CancellationToken ct
    )
    {
        var items = transaction.Items ?? [];

        // Pull at most one ADD and one DROP (if multiples appear, take first of each for our DTO)
        var add = items.FirstOrDefault(i =>
            string.Equals(i.Type, "ADD", StringComparison.OrdinalIgnoreCase)
        );
        var drop = items.FirstOrDefault(i =>
            string.Equals(i.Type, "DROP", StringComparison.OrdinalIgnoreCase)
        );

        // Determine the acting team: prefer the transaction-level teamId
        var actingTeamId = transaction.TeamId;
        var addedByTeamId = actingTeamId.HasValue ? $"t{actingTeamId.Value}" : null;

        string? addedByTeamName = null;
        string? addedByOwnerId = null;
        string? addedByOwnerName = null;

        if (actingTeamId.HasValue && teamMeta.TryGetValue(actingTeamId.Value, out var meta))
        {
            addedByTeamName = meta.Abbrev;
            addedByOwnerId = meta.OwnerSwid;
            addedByOwnerName = meta.OwnerName;
        }

        // Map players (nullable). Waivers carry an id alone, so name fallback cannot fire; the
        // shared mapper still returns the same CrosswalkHit / Unmapped shape as the roster path.
        var playerAdded = await MapWaiverPlayerAsync(add?.PlayerId, ct).ConfigureAwait(false);
        var playerDropped = await MapWaiverPlayerAsync(drop?.PlayerId, ct).ConfigureAwait(false);

        return new WaiverEntryDto(
            PlayerAdded: playerAdded,
            PlayerDropped: playerDropped,
            Status: NormalizeStatus(transaction),
            AddedByTeamId: addedByTeamId,
            AddedByTeamName: addedByTeamName,
            AddedByOwnerId: addedByOwnerId,
            AddedByOwnerName: addedByOwnerName,
            BidAmount: transaction.BidAmount.HasValue
                ? Convert.ToDecimal(transaction.BidAmount.Value)
                : null
        );
    }

    private async Task<PlayerDto?> MapWaiverPlayerAsync(long? espnPlayerId, CancellationToken ct)
    {
        if (espnPlayerId is null)
            return null;

        // ESPN sometimes uses negative ids for placeholders; let the mapper decide.
        // Id-only reference: the mapper names it from the ESPN player index before falling back.
        var mapping = await mapper
            .Map(new EspnPlayerRef(espnPlayerId.Value.ToString(CultureInfo.InvariantCulture)), ct)
            .ConfigureAwait(false);
        return mapping.Player;
    }

    // ESPN's unfiltered mTransactions2 view only returns recent activity, not the full
    // season. Loop across every scoring period instead and aggregate, de-duped by
    // transaction id (see issue #15).
    private async Task<List<EspnTransaction>> GetAllSeasonWaiversAsync(
        string leagueId,
        CancellationToken ct
    )
    {
        // Deliberately not caught here: without a scoring period range there is no safe
        // fallback loop bound, and silently narrowing to one period would reproduce the
        // exact truncation bug this method exists to fix. Let it propagate to the caller's
        // catch, which reports the read as unavailable.
        var league = await client.GetLeagueAsync(_opts.Season, leagueId, ct).ConfigureAwait(false);

        var first = league?.Status?.FirstScoringPeriod ?? 1;
        var final =
            league?.Status?.FinalScoringPeriod ?? league?.Status?.LatestScoringPeriod ?? first;
        if (final < first)
        {
            final = first;
        }

        return await ReadPeriodsAsync(leagueId, Enumerable.Range(first, final - first + 1), ct)
            .ConfigureAwait(false);
    }

    // Reads each scoring period in turn, de-duped by transaction id. A failed period fails the
    // whole read: a partial window is not "no moves".
    private async Task<List<EspnTransaction>> ReadPeriodsAsync(
        string leagueId,
        IEnumerable<int> periods,
        CancellationToken ct
    )
    {
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        var all = new List<EspnTransaction>();

        foreach (var period in periods)
        {
            var periodTxns = await client
                .GetWaiversAsync(_opts.Season, leagueId, period, ct)
                .ConfigureAwait(false);

            foreach (
                var t in periodTxns.Where(t => string.IsNullOrEmpty(t.Id) || seenIds.Add(t.Id))
            )
            {
                all.Add(t);
            }
        }

        return all;
    }
}

/// <summary>A team's abbreviation and first owner, from the league website.</summary>
internal sealed record EspnTeamMeta(string Abbrev, string? OwnerSwid, string? OwnerName);
