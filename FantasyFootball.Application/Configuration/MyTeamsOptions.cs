namespace FantasyFootball.Application.Configuration;

/// <summary>
/// Options binding for the additive "MyTeams" section — the caller's own identity per provider.
/// Sibling to <see cref="LeaguesOptions"/>, which is left untouched.
///
/// <code>
/// "MyTeams": {
///   "sleeper": "your_handle_or_user_id"   // matched against user_id AND username tokens
/// }
/// </code>
///
/// ESPN identity is derived from the existing <c>Espn.Swid</c> credential, so there is no
/// <c>MyTeams.espn</c> entry for v1. See docs/adr/0003.
/// </summary>
public sealed class MyTeamsOptions
{
    /// <summary>
    /// The caller's Sleeper identity — either a <c>username</c> (readable, but user-editable) or a
    /// numeric <c>user_id</c> (durable). Either matches, because the provider surfaces both tokens.
    /// Null/blank when unconfigured, in which case Sleeper ownership reads neutrally.
    /// </summary>
    public string? Sleeper { get; init; }
}
