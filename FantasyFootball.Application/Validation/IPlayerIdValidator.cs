public interface IPlayerIdValidator
{
    /// <summary>Throws <see cref="ValidationException"/> if playerId is invalid.</summary>
    void ValidatePlayerId(string playerId);
}
