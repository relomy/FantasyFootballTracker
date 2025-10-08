namespace FantasyFootball.Application.Errors;


/// <summary>Throw when a requested resource cannot be found.</summary>
public sealed class ResourceNotFoundException(string message) : Exception(message);