using FantasyFootball.Application.Errors;
using FantasyFootball.Application.Validation;
using Xunit;

namespace FantasyFootball.Application.Tests.Validation;

public class LeagueIdValidatorTests
{
    private readonly LeagueIdValidator _sut = new();

    [Theory]
    [InlineData("abc")]
    [InlineData("demo-league")]
    [InlineData("LEAGUE_2025")]
    [InlineData("A1_2-3")]
    public void Valid_ids_pass(string id)
    {
        _sut.ValidateLeagueId(id); // no throw
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("ab")] // too short
    [InlineData("this-id-is-way-too-long-to-be-accepted-because-it-exceeds-40-chars")]
    [InlineData("bad id with space")]
    [InlineData("bad!")]
    public void Invalid_ids_throw(string id)
    {
        Assert.Throws<ValidationException>(() => _sut.ValidateLeagueId(id));
    }
}
