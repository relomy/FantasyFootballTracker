using System;
using FantasyFootball.Application.Errors;
using FantasyFootball.Application.Validation;
using Xunit;

namespace FantasyFootball.Application.Tests.Validation;

public sealed class ProviderValidatorTests
{
    private readonly ProviderValidator _sut = new();

    [Theory]
    [InlineData("sleeper")]
    [InlineData("SLEEPER")]
    [InlineData("  sleeper  ")]
    public void ValidateProvider_Allows_Sleeper(string provider)
    {
        _sut.ValidateProvider(provider); // no exception
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateProvider_Blank_Throws(string provider)
    {
        var ex = Assert.Throws<ValidationException>(() => _sut.ValidateProvider(provider));
        Assert.Contains("provider", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("espn")]
    [InlineData("yahoo")]
    [InlineData("unknown")]
    public void ValidateProvider_Unknown_Throws(string provider)
    {
        var ex = Assert.Throws<ValidationException>(() => _sut.ValidateProvider(provider));
        Assert.Contains("unsupported", ex.Message, StringComparison.OrdinalIgnoreCase);
    }
}
