using System;
using FantasyFootball.Application.Errors;
using FantasyFootball.Application.Validation;
using Xunit;

namespace FantasyFootball.Application.Tests.Validation;

public sealed class PlayerIdValidatorTests
{
    private readonly PlayerIdValidator _sut = new();

    [Theory]
    [InlineData("4046")]
    [InlineData("p-101")]
    [InlineData("A_B-9")]
    [InlineData("Z")]
    [InlineData("x")]
    public void ValidatePlayerId_Allows_Common_Ids(string id)
    {
        _sut.ValidatePlayerId(id); // no exception
    }

    [Fact]
    public void ValidatePlayerId_Allows_Max_Length_64()
    {
        var id = new string('a', 64);
        _sut.ValidatePlayerId(id); // no exception
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidatePlayerId_Blank_Throws(string id)
    {
        var ex = Assert.Throws<ValidationException>(() => _sut.ValidatePlayerId(id));
        Assert.Contains("provided", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidatePlayerId_Too_Long_Throws()
    {
        var id = new string('a', 65); // > 64
        var ex = Assert.Throws<ValidationException>(() => _sut.ValidatePlayerId(id));
        Assert.Contains("too long", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("A B")] // space
    [InlineData("x!")] // punctuation
    [InlineData("id@1")] // symbol
    public void ValidatePlayerId_Invalid_Chars_Throws(string id)
    {
        var ex = Assert.Throws<ValidationException>(() => _sut.ValidatePlayerId(id));
        Assert.Contains("invalid characters", ex.Message, StringComparison.OrdinalIgnoreCase);
    }
}
