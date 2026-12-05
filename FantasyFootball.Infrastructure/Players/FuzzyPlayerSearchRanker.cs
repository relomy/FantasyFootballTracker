// FantasyFootball.Infrastructure/Players/FuzzyPlayerSearchRanker.cs
using System;
using System.Globalization;
using System.Text;
using FantasyFootball.Application.Players;

namespace FantasyFootball.Infrastructure.Players;

/// <summary>
/// Production scorer that encapsulates all fuzzy matching logic previously in PlayerSearchScorer.
/// - Normalizes the query internally
/// - Infers activity from nflTeam (RET/FA*/FA → inactive)
/// - Uses position/team signals as small tie-breakers
/// </summary>
public sealed class FuzzyPlayerSearchRanker : IPlayerSearchRanker
{
    /// <summary>
    /// Highest score <see cref="Score"/> can return: exact name (100) + active (15) + not FA (5)
    /// + primary fantasy position (8).
    /// </summary>
    internal const int MaxScore = 100 + 15 + 5 + 8;

    private static readonly HashSet<string> IdpOrDef = new(StringComparer.OrdinalIgnoreCase)
    {
        "DL",
        "LB",
        "DB",
        "DE",
        "DT",
        "CB",
        "S",
        "EDGE",
        "IDP",
        "DEF",
        "D/ST",
    };

    public int Score(string query, string fullName, string position, string nflTeam)
    {
        if (string.IsNullOrWhiteSpace(query) || string.IsNullOrWhiteSpace(fullName))
        {
            return int.MinValue;
        }

        var q = Normalize(query);

        // Infer activity from team
        var team = nflTeam ?? string.Empty;
        var isInactive =
            team.Equals("RET", StringComparison.OrdinalIgnoreCase)
            || team.Equals("FA", StringComparison.OrdinalIgnoreCase)
            || team.Equals("FA*", StringComparison.OrdinalIgnoreCase);
        var isActive = !isInactive;

        return ScoreInternal(
            q,
            fullName,
            position ?? string.Empty,
            team,
            isActive
        // , lastName
        );
    }

    /// <summary>Normalize for comparisons: lowercase, strip diacritics, keep letters/numbers/spaces only.</summary>
    public string Normalize(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var formD = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(formD.Length);
        foreach (var ch in formD)
        {
            var uc = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (uc == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            var c = char.ToLowerInvariant(ch);
            if (char.IsLetterOrDigit(c) || char.IsWhiteSpace(c))
            {
                sb.Append(c);
            }
        }
        return sb.ToString().Normalize(NormalizationForm.FormC).Trim();
    }

    private string ResolveLast(string? lastName, string name, string[] tokens)
    {
        if (lastName is { Length: > 0 })
        {
            return Normalize(lastName);
        }

        return tokens.Length > 0 ? tokens[^1] : name;
    }

    private int ScoreInternal(
        string normalizedQuery,
        string fullName,
        string position,
        string nflTeam,
        bool isActive
    )
    {
        if (string.IsNullOrWhiteSpace(normalizedQuery))
        {
            return int.MinValue;
        }

        var q = normalizedQuery;
        var name = Normalize(fullName);
        var tokens = name.Split(
            ' ',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );

        var lastName = ExtractLastName(fullName);

        var last = ResolveLast(lastName, name, tokens);

        // ---- Name match buckets
        int score = 0;
        if (name == q)
        {
            score = 100;
        }
        else if (name.StartsWith(q, StringComparison.Ordinal))
        {
            score = 95;
        }
        else if (last.StartsWith(q, StringComparison.Ordinal))
        {
            score = 92;
        }
        else if (tokens.Any(t => t.StartsWith(q, StringComparison.Ordinal)))
        {
            score = 88;
        }
        else if (name.Contains(q, StringComparison.Ordinal))
        {
            score = 75;
        }
        else
        {
            // bounded fuzzy (edit distance) on last name, then full name
            var dLast = BoundedLevenshtein(last, q, 2);
            var dFull = BoundedLevenshtein(name, q, 2);
            var d = Math.Min(dLast, dFull);
            if (d == 0 || d == 1)
            {
                score = 70;
            }
            else if (d == 2)
            {
                score = 60;
            }
        }

        // ---- Context boosts
        if (isActive)
        {
            score += 15;
        }

        if (!string.Equals(nflTeam, "FA", StringComparison.OrdinalIgnoreCase))
        {
            score += 5;
        }

        if (IsPrimaryFantasyPos(position))
        {
            score += 8;
        }
        else if (IsIdpOrDef(position))
        {
            score -= 20;
        }

        return score;
    }

    private static bool IsPrimaryFantasyPos(string pos) =>
        pos is not null
        && (
            pos.Equals("QB", StringComparison.OrdinalIgnoreCase)
            || pos.Equals("RB", StringComparison.OrdinalIgnoreCase)
            || pos.Equals("WR", StringComparison.OrdinalIgnoreCase)
            || pos.Equals("TE", StringComparison.OrdinalIgnoreCase)
        );

    private static bool IsIdpOrDef(string pos) => pos is not null && (IdpOrDef.Contains(pos));

    /// <summary>Levenshtein with early-exit if distance exceeds max.</summary>
    private static int BoundedLevenshtein(string a, string b, int maxDistance)
    {
        if (a == b)
        {
            return 0;
        }

        if (Math.Abs(a.Length - b.Length) > maxDistance)
        {
            return maxDistance + 1;
        }

        var n = a.Length;
        var m = b.Length;
        Span<int> prev = stackalloc int[m + 1];
        Span<int> curr = stackalloc int[m + 1];

        for (int j = 0; j <= m; j++)
        {
            prev[j] = j;
        }

        for (int i = 1; i <= n; i++)
        {
            curr[0] = i;
            var minInRow = curr[0];

            for (int j = 1; j <= m; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                curr[j] = Math.Min(Math.Min(curr[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
                if (curr[j] < minInRow)
                {
                    minInRow = curr[j];
                }
            }

            if (minInRow > maxDistance)
            {
                return maxDistance + 1;
            }

            var tmp = prev;
            prev = curr;
            curr = tmp;
        }

        return prev[m];
    }

    public string ExtractLastName(string fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return string.Empty;
        }

        var parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return string.Empty;
        }

        static bool IsSuffixToken(string s)
        {
            var span = s.AsSpan().TrimEnd('.');
            return span.Equals("Jr", StringComparison.OrdinalIgnoreCase)
                || span.Equals("Sr", StringComparison.OrdinalIgnoreCase)
                || span.Equals("II", StringComparison.OrdinalIgnoreCase)
                || span.Equals("III", StringComparison.OrdinalIgnoreCase)
                || span.Equals("IV", StringComparison.OrdinalIgnoreCase)
                || span.Equals("V", StringComparison.OrdinalIgnoreCase);
        }

        // Strip ALL trailing suffix tokens, e.g. "III Jr." → drop both
        var lastIdx = parts.Length - 1;
        while (lastIdx > 0 && IsSuffixToken(parts[lastIdx]))
        {
            lastIdx--;
        }

        // Handle "St. Brown" / "St Brown" compound last names
        if (
            lastIdx > 0
            && (
                parts[lastIdx - 1].Equals("St.", StringComparison.OrdinalIgnoreCase)
                || parts[lastIdx - 1].Equals("St", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            return $"{parts[lastIdx - 1]} {parts[lastIdx]}";
        }

        return parts[lastIdx];
    }
}
