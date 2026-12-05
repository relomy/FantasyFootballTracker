namespace FantasyFootball.Application.Players;

/// <summary>
/// Normalizes Sleeper's raw <c>injury_status</c> to the app's injury status code (GLOSSARY.md
/// "Injury status"). Matching is case-insensitive; null, blank and unrecognised values mean no
/// injury and never throw. The web derives severity from the code.
/// <code>
/// Sleeper raw    Code  Severity  Meaning (Sleeper's own wording)
/// Questionable   Q     warn      injured but may play
/// Doubtful       D     warn      very unlikely to play
/// Out            O     serious   will not play
/// IR             IR    serious   injured reserve; will not play
/// PUP            PUP   serious   physically unable to perform
/// Sus            SUS   serious   suspended; will not play
/// NA             NA    serious   not active
/// DNR            DNR   serious   did not report / holdout
/// COV            COV   serious   COVID-19 list
/// </code>
/// Verified 2026-12-05 against the live <c>/v1/players/nfl</c> payload (Questionable, Out, IR,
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

    /// <summary>The injury status code for a raw Sleeper value, or null for no injury.</summary>
    public static string? Normalize(string? raw) =>
        raw is not null && Codes.TryGetValue(raw.Trim(), out var code) ? code : null;
}
