namespace FantasyFootball.Application.Errors;

/// <summary>Throw when a requested resource cannot be found.</summary>
public sealed class ValidationException(string message) : Exception(message);
