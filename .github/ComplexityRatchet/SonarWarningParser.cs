using System.Text.RegularExpressions;

namespace ComplexityRatchet;

public sealed record ComplexityWarning(string FilePath, int Line, int Column, int Complexity);

/// <summary>
/// Parses S1541 (Cyclomatic Complexity) warnings out of `dotnet build` console output.
/// </summary>
public static partial class SonarWarningParser
{
    [GeneratedRegex(
        @"^(?<file>.+\.cs)\((?<line>\d+),(?<col>\d+)\):\s+warning\s+S1541:\s+The Cyclomatic Complexity of this .+? is (?<complexity>\d+) which is greater than \d+ authorized\.",
        RegexOptions.Compiled
    )]
    private static partial Regex WarningPattern();

    public static IEnumerable<ComplexityWarning> Parse(IEnumerable<string> buildOutputLines)
    {
        var seen = new HashSet<(string, int, int)>();

        foreach (var line in buildOutputLines)
        {
            var match = WarningPattern().Match(line);
            if (!match.Success)
            {
                continue;
            }

            var file = match.Groups["file"].Value.Trim();
            var lineNumber = int.Parse(match.Groups["line"].Value);
            var column = int.Parse(match.Groups["col"].Value);
            var complexity = int.Parse(match.Groups["complexity"].Value);

            // The same diagnostic is often reported twice (once during the initial build pass,
            // once in the trailing summary); de-dupe by location.
            if (!seen.Add((file, lineNumber, column)))
            {
                continue;
            }

            yield return new ComplexityWarning(file, lineNumber, column, complexity);
        }
    }
}
