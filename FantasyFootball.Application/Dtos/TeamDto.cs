namespace FantasyFootball.Application.Dtos;

public sealed record TeamDto(string TeamId, string Name, string Owner)
{
    /// <summary>
    /// Provider-native owner identity token(s) for this team — a list, to carry co-owners.
    /// Providers surface these (Sleeper: user_id + username for each owner/co-owner; ESPN: owner
    /// SWIDs); only the owned-by-me matcher compares them. Empty when the provider surfaces none.
    /// See docs/adr/0005 and the "owner identity token" glossary term.
    /// </summary>
    public IReadOnlyList<string> OwnerIdentityTokens { get; init; } = Array.Empty<string>();

    /// <summary>
    /// True only when the caller's identity matches one of <see cref="OwnerIdentityTokens"/>; set
    /// by the owned-by-me matcher on the roster path, never by a provider. False is neutral.
    /// </summary>
    public bool OwnedByMe { get; init; }
}
