using FantasyFootball.Application.Players;

namespace FantasyFootball.Application.Tests.Players;

// Expected codes are the agreed table (GLOSSARY.md "Injury status"), not recomputed from the code.
public sealed class InjuryVocabularyTests
{
    [Theory]
    [InlineData("Questionable", "Q")]
    [InlineData("Doubtful", "D")]
    [InlineData("Out", "O")]
    [InlineData("IR", "IR")]
    [InlineData("PUP", "PUP")]
    [InlineData("Sus", "SUS")]
    [InlineData("NA", "NA")]
    [InlineData("DNR", "DNR")]
    [InlineData("COV", "COV")]
    public void Normalizes_every_known_sleeper_value(string raw, string code)
    {
        Assert.Equal(code, InjuryVocabulary.Normalize(raw));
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
