using System.Text.Json;
using FantasyFootball.Application.Players;

namespace FantasyFootball.Application.Tests.Players;

// Expected codes come from tests/fixtures/injury-status.json, which web/src/lib/injury.test.ts also
// asserts against, so the backend and web vocabularies cannot drift apart.
public sealed class InjuryVocabularyTests
{
    private sealed record Row(string Sleeper, string Code, string Severity, string Label);

    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    private static readonly IReadOnlyList<Row> Fixture = JsonSerializer.Deserialize<List<Row>>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "injury-status.json")),
        WebJson
    )!;

    public static TheoryData<string, string> FixtureRows()
    {
        var rows = new TheoryData<string, string>();
        foreach (var row in Fixture)
            rows.Add(row.Sleeper, row.Code);
        return rows;
    }

    [Theory]
    [MemberData(nameof(FixtureRows))]
    public void Normalizes_every_value_in_the_shared_fixture(string raw, string code)
    {
        Assert.Equal(code, InjuryVocabulary.Normalize(raw));
    }

    [Fact]
    public void Knows_exactly_the_codes_in_the_shared_fixture()
    {
        Assert.Equal(
            Fixture.Select(r => r.Code).Order(StringComparer.Ordinal),
            InjuryVocabulary.KnownCodes.Order(StringComparer.Ordinal)
        );
    }

    [Theory]
    [InlineData("questionable", "Q")]
    [InlineData("OUT", "O")]
    [InlineData("ir", "IR")]
    [InlineData("sus", "SUS")]
    public void Matching_is_case_insensitive(string raw, string code)
    {
        Assert.Equal(code, InjuryVocabulary.Normalize(raw));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Missing_status_is_no_injury(string? raw)
    {
        Assert.Null(InjuryVocabulary.Normalize(raw));
    }

    [Theory]
    [InlineData("Healthy")]
    [InlineData("Probable")]
    [InlineData("Day-To-Day")]
    [InlineData("Some New Status")]
    public void Unrecognised_status_is_no_injury_without_throwing(string raw)
    {
        Assert.Null(InjuryVocabulary.Normalize(raw));
    }
}
