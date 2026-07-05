namespace GoServer.Models;

// DB entity
public class UserEntity
{
    public Guid     Id       { get; set; }
    public string   Username { get; set; } = "";
    public int      Rating   { get; set; } = 750;

    public int      Wins     { get; set; } = 0;
    public int      Losses   { get; set; } = 0;
    public int      Draws    { get; set; } = 0;
    public int      AvatarId { get; set; } = 1;
}

// ── DTOs ─────────────────────────────────────────────────────
public record PlayerDto(Guid Id, string Username, int Rating, int AvatarId);

public record RecoverAccountRequest(string RecoveryCode);

public record MatchFoundDto(string MatchId, string Color, PlayerDto Opponent);
public record MoveDto(int X, int Y, int MoveNumber);
public record PassDto(int MoveNumber);

// Internal
public record QueueEntry(Guid UserId, string Username, int Rating, string ConnectionId, int BoardSize);
public record ActiveMatch(string MatchId, string Room, Guid BlackPlayerId, Guid WhitePlayerId);
public record CreateAccountRequest(string Username);
public record UpdateAvatarRequest(int AvatarId);