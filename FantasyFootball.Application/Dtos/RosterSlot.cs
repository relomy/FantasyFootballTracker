namespace FantasyFootball.Application.Dtos;

/// <summary>
/// Where a rostered player sits in the lineup (GLOSSARY.md "Roster slot"). Set by the provider,
/// the only party that knows slots. <see cref="Unknown"/> (the default) means the provider could
/// not tell; it is never folded into <see cref="Bench"/>.
/// </summary>
public enum RosterSlot
{
    Unknown = 0,
    Starter,
    Bench,
    Reserve,
}
