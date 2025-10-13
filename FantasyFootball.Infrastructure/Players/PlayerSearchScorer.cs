using System.Globalization;
using System.Text;

namespace FantasyFootball.Infrastructure.Players;

/// <summary>Fast, allocation-light scoring for player-name search.</summary>
internal static class PlayerSearchScorer
{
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

    public static int Score(
        string query,
        string fullName,
        string position,
        string nflTeam,
        bool isActive,
        string? lastName = null
    )
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return int.MinValue;
        }

        var q = Normalize(query);
        var name = Normalize(fullName);
        var tokens = name.Split(
            ' ',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
        );
        var last = lastName is { Length: > 0 }
            ? Normalize(lastName)
            : (tokens.Length > 0 ? tokens[^1] : name);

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

    /// <summary>Normalize for comparisons: lowercase, strip diacritics, keep letters/numbers/spaces only.</summary>
    public static string Normalize(string s)
    {
        if (string.IsNullOrEmpty(s))
        {
            return string.Empty;
        }

        var formD = s.Normalize(NormalizationForm.FormD);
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
}
