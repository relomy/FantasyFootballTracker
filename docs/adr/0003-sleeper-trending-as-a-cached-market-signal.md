# 3. Treat Sleeper trending as a cached market signal

Date: 2026-08-15

## Status

Accepted

## Decision

The trending view will treat Sleeper's Adds and Drops endpoint as a distinct Sleeper-market signal,
not as a provider-neutral ownership or transaction record. Adds and Drops remain separate ranked
lists ordered by Sleeper's returned activity count. Results are fetched through a server-side cache
keyed by activity type, lookback window, and limit, with a substantially shorter freshness policy
than the 24-hour player-catalog refresh. Requests inside the freshness window use cached data; when
an expired refresh fails, the last successful result may be served with an explicit stale indicator.
Ownership is enriched separately across all configured leagues/providers and must not be presented as
if it contributed to Sleeper's trend count.

## Consequences

- The UI can support preset lookbacks without inventing a combined net-trend score.
- A transient Sleeper outage does not erase the last useful discovery result, but freshness must be
  visible.
- Cache entries and ownership data represent related snapshots, not one atomic cross-provider view.
- The prototype must test how best to present Adds, Drops, and compact ownership summaries together;
  layout is intentionally not decided by this ADR.
