using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Dapper;
using GoServer.Data;
using GoServer.Models;
using GoServer.Services;

namespace GoServer.Hubs;

public class GoWebSocketHandler(
    UserService userSvc,
    MatchmakingService matchmaking,
    GameStateService gameState,
    MatchRepository matchRepo)
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private const int IncrementSeconds  = 1;
    private const int ReconnectGraceMs  = 30_000; // 30s để quay lại trước khi xử thua

    private static readonly ConcurrentDictionary<string, (WebSocket ws, Guid userId)>
        _clients = new();
    private static readonly ConcurrentDictionary<string, HashSet<string>>
        _rooms = new();

    private static int GetMainTimeSeconds(int boardSize) => boardSize switch
    {
        9  => 180, 13 => 300, 19 => 420, _ => 180
    };

    public async Task HandleAsync(HttpContext ctx, WebSocket ws)
    {
        var userIdStr = ctx.Request.Query["userId"].ToString();
        if (!Guid.TryParse(userIdStr, out var userId) ||
            !await userSvc.ValidateUserIdAsync(userId))
        {
            await ws.CloseAsync(WebSocketCloseStatus.PolicyViolation,
                "Invalid or missing userId", CancellationToken.None);
            return;
        }

        var connId = Guid.NewGuid().ToString("N");
        _clients[connId] = (ws, userId);

        var player = await userSvc.GetByIdAsync(userId);
        if (player != null) await SendAsync(ws, "profile", player);

        // Nếu userId đang thuộc 1 trận chưa kết thúc → đây là reconnect, không phải kết nối mới
        var existingMatchId = gameState.FindMatchIdByUser(userId);
        if (existingMatchId != null)
            await HandleReconnect(connId, userId, existingMatchId);

        var buffer = new byte[4096];
        try
        {
            while (ws.State == WebSocketState.Open)
            {
                var result = await ws.ReceiveAsync(buffer, CancellationToken.None);
                if (result.MessageType == WebSocketMessageType.Close) break;

                var json = Encoding.UTF8.GetString(buffer, 0, result.Count);
                await HandleMessage(connId, userId, json);
            }
        }
        finally
        {
            _clients.TryRemove(connId, out _);
            matchmaking.Dequeue(userId);
            foreach (var room in _rooms.Values) room.Remove(connId);

            await HandlePlayerDisconnected(userId, connId);
        }
    }

    private async Task HandleMessage(string connId, Guid userId, string json)
    {
        WsMessage? msg;
        try { msg = JsonSerializer.Deserialize<WsMessage>(json, JsonOpts); }
        catch { return; }
        if (msg == null) return;

        var ws = _clients[connId].ws;

        switch (msg.Event)
        {
            case "join_queue":
                var join = msg.Data.Deserialize<JoinQueuePayload>(JsonOpts)!;
                await HandleJoinQueue(connId, userId, ws, join.BoardSize);
                break;
            case "leave_queue":
                matchmaking.Dequeue(userId);
                await SendAsync(ws, "queue_left", new { });
                break;
            case "send_move":
                var move = msg.Data.Deserialize<SendMovePayload>(JsonOpts)!;
                await HandleMove(connId, userId, move);
                break;
            case "pass":
                var pass = msg.Data.Deserialize<PassPayload>(JsonOpts)!;
                await HandlePass(connId, userId, pass);
                break;
            case "resign":
                var resign = msg.Data.Deserialize<ResignPayload>(JsonOpts)!;
                await HandleResign(userId, resign.MatchId);
                break;
        }
    }

    // ── Join Queue + Tạo trận ────────────────────────────────────────
    private async Task HandleJoinQueue(string connId, Guid userId, WebSocket ws, int boardSize)
    {
        var player = await userSvc.GetByIdAsync(userId);
        if (player == null) return;

        var entry = new QueueEntry(player.Id, player.Username, player.Rating, connId, boardSize);
        if (!matchmaking.Enqueue(entry))
        {
            await SendAsync(ws, "error", new { message = "Bạn đã trong hàng chờ" });
            return;
        }

        await SendAsync(ws, "queue_joined", new { position = matchmaking.QueueCount(boardSize) });

        if (!matchmaking.TryMatch(boardSize, out var pair) || pair == null) return;

        var (a, b) = pair.Value;
        bool aIsBlack = Random.Shared.Next(2) == 0;
        var black = aIsBlack ? a : b;
        var white = aIsBlack ? b : a;

        var matchGuid = Guid.NewGuid();
        var matchId   = matchGuid.ToString("N");
        var room      = $"match-{matchId}";
        int mainTimeSec  = GetMainTimeSeconds(boardSize);

        _rooms[room] = [black.ConnectionId, white.ConnectionId];
        matchmaking.AddMatch(new ActiveMatch(matchId, room, black.UserId, white.UserId));
        gameState.CreateGame(matchId, boardSize, black.UserId, white.UserId, mainTimeSec, IncrementSeconds);

        var state = gameState.Get(matchId)!;
        state.BlackConnId = black.ConnectionId;
        state.WhiteConnId = white.ConnectionId;

        await matchRepo.CreateMatchAsync(matchGuid, black.UserId, white.UserId,
                                        boardSize, mainTimeSec, IncrementSeconds);
        var timeInfo = new { mainTimeSeconds = mainTimeSec, incrementSeconds = IncrementSeconds };

        await SendToConnection(black.ConnectionId, "match_found", new {
            matchId, room, color = "black", boardSize,
            opponent = new { white.Username, white.Rating }, time = timeInfo
        });
        await SendToConnection(white.ConnectionId, "match_found", new {
            matchId, room, color = "white", boardSize,
            opponent = new { black.Username, black.Rating }, time = timeInfo
        });

        ScheduleTimeout(matchId, state);
    }

    // ── Đặt đá ─────────────────────────────────────────────────────────
    private async Task HandleMove(string senderConnId, Guid userId, SendMovePayload move)
    {
        var room = $"match-{move.MatchId}";
        if (!_rooms.TryGetValue(room, out var members)) return;

        var state = gameState.Get(move.MatchId);
        if (state == null) return;

        bool isBlack = false, valid = false, timedOut = false;
        string? invalidReason = null, timeoutResult = null;
        Guid timeoutWinnerId = default;

        lock (state)
        {
            if (state.IsGameOver) return;
            bool isBlackPlayer = state.BlackPlayerId == userId;
            bool isWhitePlayer = state.WhitePlayerId == userId;
            if (!isBlackPlayer && !isWhitePlayer) return;
            isBlack = isBlackPlayer;

            if (state.IsBlackTurn != isBlack)
                invalidReason = "Chưa tới lượt của bạn";
            else
                valid = MoveValidator.IsValidMove(state.Board, state.KoBoard, move.X, move.Y, isBlack, out invalidReason);

            if (valid)
            {
                state.TimerCts?.Cancel();
                if (!TryDeductAndIncrement(state, isBlack))
                {
                    state.IsGameOver = true;
                    timedOut = true;
                    timeoutResult   = isBlack ? "W+T" : "B+T";
                    timeoutWinnerId = isBlack ? state.WhitePlayerId : state.BlackPlayerId;
                }
                else
                {
                    state.KoBoard = state.Board.Clone();
                    state.Board   = MoveValidator.SimulateMove(state.Board, move.X, move.Y, isBlack);
                    state.ConsecutivePasses = 0;
                    state.IsBlackTurn = !isBlack;
                    state.MoveNumber++;
                    state.TurnStartUtc = DateTime.UtcNow;
                    state.LastMoveCol = move.X;
                    state.LastMoveRow = move.Y;
                }
            }
        }

        if (timedOut) { await EndMatch(move.MatchId, room, members, timeoutResult!, timeoutWinnerId); return; }
        if (!valid) { await SendToConnection(senderConnId, "error", new { message = invalidReason }); return; }

        await matchRepo.SaveMoveAsync(Guid.Parse(move.MatchId), state.MoveNumber, isBlack,
                                        move.X, move.Y, state.BlackMainMs, state.WhiteMainMs);   

         await BroadcastTurnUpdate(move.MatchId, state, members);
        foreach (var connId in members.Where(c => c != senderConnId))
            await SendToConnection(connId, "opponent_move", new { move.X, move.Y, moveNumber = state.MoveNumber });

        ScheduleTimeout(move.MatchId, state);
    }

    // ── Pass ───────────────────────────────────────────────────────────
    private async Task HandlePass(string senderConnId, Guid userId, PassPayload pass)
    {
        var room = $"match-{pass.MatchId}";
        if (!_rooms.TryGetValue(room, out var members)) return;

        var state = gameState.Get(pass.MatchId);
        if (state == null) return;

        bool isBlack = false, isDoublePass = false, timedOut = false;
        string? timeoutResult = null;
        Guid timeoutWinnerId = default;

        lock (state)
        {
            if (state.IsGameOver) return;
            bool isBlackPlayer = state.BlackPlayerId == userId;
            bool isWhitePlayer = state.WhitePlayerId == userId;
            if (!isBlackPlayer && !isWhitePlayer) return;
            if (state.IsBlackTurn != isBlackPlayer) return;

            isBlack = isBlackPlayer;
            state.TimerCts?.Cancel();

            if (!TryDeductAndIncrement(state, isBlack))
            {
                state.IsGameOver = true;
                timedOut = true;
                timeoutResult   = isBlack ? "W+T" : "B+T";
                timeoutWinnerId = isBlack ? state.WhitePlayerId : state.BlackPlayerId;
            }
            else
            {
                state.KoBoard = null;
                state.ConsecutivePasses++;
                state.IsBlackTurn = !isBlack;
                state.MoveNumber++;
                state.TurnStartUtc = DateTime.UtcNow;
                state.LastMoveCol = -1;
                state.LastMoveRow = -1;

                isDoublePass = state.ConsecutivePasses >= 2;
                if (isDoublePass) state.IsGameOver = true;
            }
        }

        if (timedOut) { await EndMatch(pass.MatchId, room, members, timeoutResult!, timeoutWinnerId); return; }

        await matchRepo.SavePassAsync(Guid.Parse(pass.MatchId), state.MoveNumber, isBlack,
                                        state.BlackMainMs, state.WhiteMainMs);
                                    
        if (!isDoublePass) await BroadcastTurnUpdate(pass.MatchId, state, members);
        foreach (var connId in members.Where(c => c != senderConnId))
            await SendToConnection(connId, "opponent_pass", new { moveNumber = state.MoveNumber });

        // if (isDoublePass) await EndMatch(pass.MatchId, room, members, "Double pass", null);
        if (isDoublePass) await EndMatch(pass.MatchId, room, members, "Draw", null);
        else ScheduleTimeout(pass.MatchId, state);
    }

    // ── Resign ───────────────────────────────────────────────────────
    private async Task HandleResign(Guid userId, string matchId)
    {
        var room = $"match-{matchId}";
        if (!_rooms.TryGetValue(room, out var members)) return;

        var state = gameState.Get(matchId);
        if (state == null) return;

        bool resignerIsBlack;
        Guid winnerId;

        lock (state)
        {
            if (state.IsGameOver) return;
            state.TimerCts?.Cancel();
            state.ReconnectCts?.Cancel();
            state.IsGameOver = true;
            resignerIsBlack = state.BlackPlayerId == userId;
            winnerId = resignerIsBlack ? state.WhitePlayerId : state.BlackPlayerId;
        }

        string result = resignerIsBlack ? "W+R" : "B+R";
        await EndMatch(matchId, room, members, result, winnerId);
    }

    // ── Disconnect → grace period 30s rồi mới xử thua ──────────────────
    private async Task HandlePlayerDisconnected(Guid userId, string connId)
    {
        var matchId = gameState.FindMatchIdByUser(userId);
        if (matchId == null) return;

        var state = gameState.Get(matchId);
        if (state == null) return;

        CancellationTokenSource cts;
        lock (state)
        {
            if (state.IsGameOver) return;

            bool isBlack = state.BlackPlayerId == userId;
            string? trackedConnId = isBlack ? state.BlackConnId : state.WhiteConnId;
            // Nếu connId này không còn được track (đã có reconnect khác thay vào) → bỏ qua
            if (trackedConnId != connId) return;

            // PAUSE TIMER: snapshot thời gian còn lại tại thời điểm disconnect.
            // Phải làm trước khi cancel để ScheduleTimeout sau khi reconnect
            // dùng đúng giá trị, và để TryDeductAndIncrement không tính lại
            // khoảng thời gian ngắt kết nối khi người chơi đặt nước tiếp theo.
            long elapsedMs = (long)(DateTime.UtcNow - state.TurnStartUtc).TotalMilliseconds;
            if (elapsedMs < 0) elapsedMs = 0;
            if (state.IsBlackTurn)
                state.BlackMainMs = Math.Max(0, state.BlackMainMs - elapsedMs);
            else
                state.WhiteMainMs = Math.Max(0, state.WhiteMainMs - elapsedMs);

            state.TimerCts?.Cancel();
            state.TimerCts = null;

            state.DisconnectedPlayerId = userId;
            cts = new CancellationTokenSource();
            state.ReconnectCts = cts;
        }

        var room = $"match-{matchId}";
        if (_rooms.TryGetValue(room, out var members))
            foreach (var c in members)
                await SendToConnection(c, "opponent_disconnected",
                    new { reconnectWindowSeconds = ReconnectGraceMs / 1000 });

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(ReconnectGraceMs, cts.Token);
                await HandleReconnectTimeout(matchId, userId, cts);
            }
            catch (TaskCanceledException) { /* đã reconnect kịp */ }
        });
    }

    private async Task HandleReconnectTimeout(string matchId, Guid userId, CancellationTokenSource firedCts)
    {
        var state = gameState.Get(matchId);
        if (state == null) return;

        bool resignerIsBlack;
        Guid winnerId;

        lock (state)
        {
            if (state.IsGameOver) return;
            if (state.ReconnectCts != firedCts) return; // đã reconnect, cts khác đã thay thế
            if (state.DisconnectedPlayerId != userId) return;

            state.TimerCts?.Cancel();
            state.IsGameOver = true;
            resignerIsBlack = state.BlackPlayerId == userId;
            winnerId = resignerIsBlack ? state.WhitePlayerId : state.BlackPlayerId;
        }

        var room = $"match-{matchId}";
        if (!_rooms.TryGetValue(room, out var members)) return;

        string result = resignerIsBlack ? "W+R" : "B+R";
        await EndMatch(matchId, room, members, result, winnerId);
    }

    // ── Reconnect: khôi phục lại trận cho client vừa quay lại ─────────
    private async Task HandleReconnect(string connId, Guid userId, string matchId)
    {
        var state = gameState.Get(matchId);
        if (state == null) return;

        bool isBlack;
        int[] flatBoard;
        int boardSize;

        lock (state)
        {
            if (state.IsGameOver) return;

            isBlack = state.BlackPlayerId == userId;

            state.ReconnectCts?.Cancel();
            state.ReconnectCts = null;
            state.DisconnectedPlayerId = null;

            if (isBlack) state.BlackConnId = connId; else state.WhiteConnId = connId;

            // RESUME TIMER: đặt lại mốc thời gian bắt đầu lượt về "ngay bây giờ".
            // Cần thiết vì HandlePlayerDisconnected đã deduct elapsed vào BlackMainMs/WhiteMainMs,
            // nên TryDeductAndIncrement phải tính từ điểm reconnect, không phải từ lúc bắt đầu lượt gốc.
            state.TurnStartUtc = DateTime.UtcNow;

            boardSize = state.Board.Size;
            flatBoard = new int[boardSize * boardSize];
            for (int c = 0; c < boardSize; c++)
                for (int r = 0; r < boardSize; r++)
                    flatBoard[c * boardSize + r] = (int)state.Board.Get(c, r);
        }

        // Khởi động lại timer với thời gian còn lại đã được cập nhật đúng ở bước pause.
        // ScheduleTimeout đọc BlackMainMs/WhiteMainMs — sau khi pause, đây là giá trị chính xác.
        ScheduleTimeout(matchId, state);

        Guid opponentId = isBlack ? state.WhitePlayerId : state.BlackPlayerId;
        var opponentProfile = await userSvc.GetByIdAsync(opponentId);

        var room = $"match-{matchId}";
        if (!_rooms.TryGetValue(room, out var members))
        {
            members = new HashSet<string>();
            _rooms[room] = members;
        }
        members.Add(connId);

        await SendToConnection(connId, "reconnect_match", new
        {
            matchId,
            color = isBlack ? "black" : "white",
            boardSize,
            board = flatBoard,
            isBlackTurn = state.IsBlackTurn,
            moveNumber = state.MoveNumber,
            blackMainMs = state.BlackMainMs,
            whiteMainMs = state.WhiteMainMs,
            incrementSeconds = state.IncrementMs / 1000,
            lastMoveCol = state.LastMoveCol,
            lastMoveRow = state.LastMoveRow,
            opponent = opponentProfile == null ? null : new { opponentProfile.Username, opponentProfile.Rating }
        });

        foreach (var c in members.Where(c => c != connId))
            await SendToConnection(c, "opponent_reconnected", new { });
    }

    // ── Timer helpers ───────────────────────────────────────────────
    private static bool TryDeductAndIncrement(ServerGameState state, bool isBlack)
    {
        long elapsedMs = (long)(DateTime.UtcNow - state.TurnStartUtc).TotalMilliseconds;
        if (elapsedMs < 0) elapsedMs = 0;

        if (isBlack)
        {
            state.BlackMainMs -= elapsedMs;
            if (state.BlackMainMs <= 0) { state.BlackMainMs = 0; return false; }
            state.BlackMainMs += state.IncrementMs;
        }
        else
        {
            state.WhiteMainMs -= elapsedMs;
            if (state.WhiteMainMs <= 0) { state.WhiteMainMs = 0; return false; }
            state.WhiteMainMs += state.IncrementMs;
        }
        return true;
    }

    private void ScheduleTimeout(string matchId, ServerGameState state)
    {
        var cts = new CancellationTokenSource();
        state.TimerCts = cts;

        long remainingMs;
        lock (state) { remainingMs = state.IsBlackTurn ? state.BlackMainMs : state.WhiteMainMs; }

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay((int)Math.Max(remainingMs, 0), cts.Token);
                await HandleTimeout(matchId, cts);
            }
            catch (TaskCanceledException) { }
        });
    }

    private async Task HandleTimeout(string matchId, CancellationTokenSource firedCts)
    {
        var state = gameState.Get(matchId);
        if (state == null) return;

        bool blackTimedOut;
        Guid winnerId;
        string result;

        lock (state)
        {
            if (state.IsGameOver || state.TimerCts != firedCts) return;
            state.IsGameOver = true;
            blackTimedOut = state.IsBlackTurn;
            winnerId = blackTimedOut ? state.WhitePlayerId : state.BlackPlayerId;
            result = blackTimedOut ? "W+T" : "B+T";
        }

        var room = $"match-{matchId}";
        if (!_rooms.TryGetValue(room, out var members)) return;

        await EndMatch(matchId, room, members, result, winnerId);
    }

    private async Task BroadcastTurnUpdate(string matchId, ServerGameState state, HashSet<string> members)
    {
        object payload;
        lock (state)
        {
            payload = new {
                matchId, moveNumber = state.MoveNumber, isBlackTurn = state.IsBlackTurn,
                blackMainMs = state.BlackMainMs, whiteMainMs = state.WhiteMainMs,
            };
        }
        foreach (var connId in members)
            await SendToConnection(connId, "turn_update", payload);
    }

    private async Task EndMatch(string matchId, string room, HashSet<string> members,
                                string result, Guid? winnerId)
    {
        var state = gameState.Get(matchId);
        state?.TimerCts?.Cancel();
        state?.ReconnectCts?.Cancel();

        await matchRepo.FinishMatchAsync(Guid.Parse(matchId), result, winnerId);

        foreach (var connId in members)
            await SendToConnection(connId, "game_over", new { reason = result, winnerId });

        _rooms.TryRemove(room, out _);
        gameState.Remove(matchId);
        matchmaking.RemoveMatch(matchId);
    }

    private static async Task SendAsync(WebSocket ws, string evt, object data)
    {
        if (ws.State != WebSocketState.Open) return;
        var json  = JsonSerializer.Serialize(new { @event = evt, data }, JsonOpts);
        var bytes = Encoding.UTF8.GetBytes(json);
        await ws.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None);
    }

    private static async Task SendToConnection(string connId, string evt, object data)
    {
        if (_clients.TryGetValue(connId, out var client))
            await SendAsync(client.ws, evt, data);
    }
}

public record WsMessage(string Event, JsonElement Data);
public record JoinQueuePayload(int BoardSize);
public record SendMovePayload(string MatchId, int X, int Y, int MoveNumber);
public record PassPayload(string MatchId, int MoveNumber);
public record ResignPayload(string MatchId);