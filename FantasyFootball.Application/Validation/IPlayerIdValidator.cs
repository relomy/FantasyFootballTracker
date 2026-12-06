using FantasyFootball.Application.Errors;

namespace FantasyFootball.Application.Validation;

public interface IPlayerIdValidator
{
    /// <summary>Throws <see cref="ValidationException"/> if playerId is invalid.</summary>
    void ValidatePlayerId(string playerId);
}
