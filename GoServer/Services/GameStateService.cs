using System.Collections.Concurrent;

namespace GoServer.Services;

public class ServerGameState
{
    public BoardState Board;
    public BoardState? KoBoard;
    public bool  IsBlackTurn = true;
    public int   ConsecutivePasses;
    public int   MoveNumber;
    public bool  IsGameOver;
    public Guid  BlackPlayerId;
    public Guid  WhitePlayerId;

    // ── Timer ─────────────────────────────────────────────────────────────
    public long IncrementMs;
    public long BlackMainMs;
    public long WhiteMainMs;
    public DateTime TurnStartUtc;
    public CancellationTokenSource? TimerCts;

    // ── Connection tracking (để targeted send + reconnect) ─────────────────
    public string? BlackConnId;
    public string? WhiteConnId;

    // ── Reconnect ─────────────────────────────────────────────────────────
    public Guid? DisconnectedPlayerId;           // null = cả 2 đang kết nối
    public CancellationTokenSource? ReconnectCts;

    // ── Last move (để client restore mark sau reconnect) ───────────────────
    public int LastMoveCol = -1;   // -1 = pass hoặc chưa có nước nào
    public int LastMoveRow = -1;
}

public class GameStateService
{
    private readonly ConcurrentDictionary<string, ServerGameState> _games = new();

    public void CreateGame(string matchId, int boardSize, Guid blackId, Guid whiteId,
                           int mainTimeSeconds, int incrementSeconds)
    {
        _games[matchId] = new ServerGameState
        {
            Board          = new BoardState(boardSize),
            KoBoard        = null,
            BlackPlayerId  = blackId,
            WhitePlayerId  = whiteId,
            IncrementMs    = incrementSeconds * 1000L,
            BlackMainMs    = mainTimeSeconds * 1000L,
            WhiteMainMs    = mainTimeSeconds * 1000L,
            TurnStartUtc   = DateTime.UtcNow,
        };
    }

    public ServerGameState? Get(string matchId) =>
        _games.TryGetValue(matchId, out var g) ? g : null;

    public void Remove(string matchId) => _games.TryRemove(matchId, out _);

    public string? FindMatchIdByUser(Guid userId)
    {
        foreach (var kv in _games)
            if (kv.Value.BlackPlayerId == userId || kv.Value.WhitePlayerId == userId)
                return kv.Key;
        return null;
    }
}