namespace FantasyFootball.Application.Errors;

/// <summary>
/// Thrown when a provider could not load a league's data. It is never an empty result: an empty
/// roster means the league loaded with no teams (see docs/adr/0004).
/// </summary>
public sealed class ProviderUnavailableException : Exception
{
    public ProviderUnavailableException(string message)
        : base(message) { }

    public ProviderUnavailableException(string message, Exception innerException)
        : base(message, innerException) { }
}
