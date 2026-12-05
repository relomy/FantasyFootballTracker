namespace FantasyFootball.Application.Players;

/// <summary>
/// Normalizes Sleeper's raw <c>injury_status</c> to the app's injury status code (GLOSSARY.md
/// "Injury status"). Matching is case-insensitive; null, blank and unrecognised values mean no
/// injury and never throw. The web derives severity and label from the code.
/// <code>
/// Sleeper raw    Code  Severity  Label
/// Questionable   Q     warn      Questionable
/// Doubtful       D     warn      Doubtful
/// Out            O     serious   Out
/// IR             IR    serious   Injured reserve
/// PUP            PUP   serious   Physically unable to perform
/// Sus            SUS   serious   Suspended
/// NA             NA    serious   Not active
/// DNR            DNR   serious   Did not report
/// COV            COV   serious   COVID-19 list
/// </code>
/// tests/fixtures/injury-status.json holds this table; backend and web tests both assert against
/// it. Verified 2026-12-05 against the live <c>/v1/players/nfl</c> payload (Questionable, Out, IR,
/// PUP, Sus, NA, COV) and Sleeper's web app, whose league settings name Doubtful and DNR as tags.
/// </summary>
public static class InjuryVocabulary
{
    private static readonly IReadOnlyDictionary<string, string> Codes = new Dictionary<
        string,
        string
    >(StringComparer.OrdinalIgnoreCase)
    {
        ["Questionable"] = "Q",
        ["Doubtful"] = "D",
        ["Out"] = "O",
        ["IR"] = "IR",
        ["PUP"] = "PUP",
        ["Sus"] = "SUS",
        ["NA"] = "NA",
        ["DNR"] = "DNR",
        ["COV"] = "COV",
    };

    /// <summary>Every injury status code this vocabulary produces.</summary>
    public static IEnumerable<string> KnownCodes => Codes.Values;

    /// <summary>The injury status code for a raw Sleeper value, or null for no injury.</summary>
    public static string? Normalize(string? raw) =>
        raw is not null && Codes.TryGetValue(raw.Trim(), out var code) ? code : null;
}
