namespace FantasyFootball.Application.Validation;

public interface IProviderValidator
{
    /// <summary>Throws if the provider name is invalid or unsupported.</summary>
    void ValidateProvider(string provider);
}
