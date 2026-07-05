using System;
using System.Text;
using NativeWebSocket;
using UnityEngine;

/// <summary>
/// Kết nối WebSocket realtime tới GoServer — matchmaking + gameplay.
/// Gọi Connect() sau khi AccountManager.Instance.IsReady == true.
/// </summary>
public class NetworkManager : MonoBehaviour
{
    public static NetworkManager Instance { get; private set; }

    private WebSocket _socket;
    private string _matchId;

    public event Action<PlayerProfile> OnProfileReceived;
    public event Action<MatchFoundData> OnMatchFound;
    public event Action<int, int, int> OnOpponentMove; // x, y, moveNumber
    public event Action<int> OnOpponentPass;
    public event Action<string> OnGameOver;
    public event Action<string> OnServerError;
    public event Action<TurnUpdateData> OnTurnUpdate;
    public event Action<ReconnectData> OnReconnectMatch;
    public event Action OnOpponentReconnected;
    public event Action<int> OnOpponentDisconnected;

    private bool _shouldReconnect = false;
    public bool IsConnected { get; private set; }
    
    private bool _isConnecting;

    void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    void Update() => _socket?.DispatchMessageQueue();

    // ── Kết nối — gọi sau khi AccountManager sẵn sàng ─────────────
    // public async void Connect()
    // {
    //     var userId = AccountManager.Instance.UserId;
    //     _socket = new WebSocket($"ws://{wsHost}/ws/game?userId={userId}");

    //     _socket.OnMessage += bytes => HandleMessage(Encoding.UTF8.GetString(bytes));
    //     _socket.OnError += e => Debug.LogError($"[WS] Error: {e}");
    //     _socket.OnClose += closeCode => Debug.Log($"[WS] Closed: {closeCode}");

    //     await _socket.Connect();
    // }

    async void OnDestroy()
    {
        _shouldReconnect = false;
        if (_socket != null) await _socket.Close();
    }

    public async void Connect()
    {
        if (_isConnecting || IsConnected) return;
        _isConnecting = true;
        _shouldReconnect = true;

        var userId = AccountManager.Instance.UserId;
        var scheme = ServerConfig.Instance.WsScheme;
        var wsHost = ServerConfig.Instance.WsHost;
        _socket = new WebSocket($"ws://{wsHost}/ws/game?userId={userId}");

        _socket.OnOpen += () => { IsConnected = true; _isConnecting = false; };
        _socket.OnMessage += bytes => HandleMessage(Encoding.UTF8.GetString(bytes));
        _socket.OnError += e => Debug.LogError($"[WS] Error: {e}");
        _socket.OnClose += code =>
        {
            IsConnected = false;
            _isConnecting = false;
            Debug.Log($"[WS] Closed: {code}");
            if (!_shouldReconnect) return;
            MainThread.Run(async () =>
            {
                await System.Threading.Tasks.Task.Delay(2000);
                if (_shouldReconnect && AccountManager.Instance.IsReady)
                    Connect();
            });
        };

        await _socket.Connect();
    }

    // ── Parse message: đọc "event" trước, rồi parse full theo type tương ứng ──
    // (JsonUtility không hỗ trợ field kiểu "object" động, nên cần 2 bước)
    private void HandleMessage(string json)
    {
        var header = JsonUtility.FromJson<EventHeader>(json);

        switch (header.@event)
        {
            case "profile":
                var p = JsonUtility.FromJson<ProfileEnvelope>(json);
                MainThread.Run(() => OnProfileReceived?.Invoke(p.data));
                break;

            case "match_found":
                var m = JsonUtility.FromJson<MatchFoundEnvelope>(json);
                _matchId = m.data.matchId;
                MainThread.Run(() => OnMatchFound?.Invoke(m.data));
                break;

            case "opponent_move":
                var mv = JsonUtility.FromJson<MoveEnvelope>(json);
                MainThread.Run(() => OnOpponentMove?.Invoke(mv.data.x, mv.data.y, mv.data.moveNumber));
                break;

            case "opponent_pass":
                var ps = JsonUtility.FromJson<PassEnvelope>(json);
                MainThread.Run(() => OnOpponentPass?.Invoke(ps.data.moveNumber));
                break;
            case "turn_update":
                var tu = JsonUtility.FromJson<TurnUpdateEnvelope>(json);
                MainThread.Run(() => OnTurnUpdate?.Invoke(tu.data));
                break;
            case "reconnect_match":
                var rm = JsonUtility.FromJson<ReconnectMatchEnvelope>(json);
                _matchId = rm.data.matchId; // cập nhật matchId cho SendMove/Pass/Resign tiếp theo
                MainThread.Run(() => OnReconnectMatch?.Invoke(rm.data));
                break;
            case "opponent_disconnected":
                var od = JsonUtility.FromJson<DisconnectedEnvelope>(json);
                MainThread.Run(() => OnOpponentDisconnected?.Invoke(od.data.reconnectWindowSeconds));
                break;
            case "opponent_reconnected":
                MainThread.Run(() => OnOpponentReconnected?.Invoke());
                break;
            case "game_over":
                var go = JsonUtility.FromJson<GameOverEnvelope>(json);
                MainThread.Run(() => OnGameOver?.Invoke(go.data.reason));
                break;
            case "error":
                var err = JsonUtility.FromJson<ErrorEnvelope>(json);
                MainThread.Run(() => OnServerError?.Invoke(err.data.message));
                break;
        }
    }

    // ── Gửi events lên server ─────────────────────────────────────
    private async void Emit(string evt, object payload)
    {
        if (_socket == null || _socket.State != WebSocketState.Open) return;
        var json = $"{{\"event\":\"{evt}\",\"data\":{JsonUtility.ToJson(payload)}}}";
        await _socket.SendText(json);
    }

    public void JoinQueue(int boardSize) =>
        Emit("join_queue", new JoinQueuePayload { boardSize = boardSize });

    public void LeaveQueue() => Emit("leave_queue", new EmptyPayload());

    public void SendMove(int x, int y, int moveNumber) =>
        Emit("send_move", new SendMovePayload { matchId = _matchId, x = x, y = y, moveNumber = moveNumber });

    public void SendPass(int moveNumber) =>
        Emit("pass", new PassPayload { matchId = _matchId, moveNumber = moveNumber });

    public void SendResign() =>
        Emit("resign", new ResignPayload { matchId = _matchId });
}

// ── Wire format envelopes (khớp camelCase với server) ─────────────
// Lưu ý: MatchFoundData và JoinQueuePayload đã định nghĩa trong MatchFoundData.cs,
// KHÔNG khai báo lại ở đây.
[Serializable] public class EventHeader { public string @event; }

[Serializable] public class ProfileEnvelope { public string @event; public PlayerProfile data; }
[Serializable] public class MatchFoundEnvelope { public string @event; public MatchFoundData data; }
[Serializable] public class MoveEnvelope { public string @event; public MoveData data; }
[Serializable] public class PassEnvelope { public string @event; public PassData data; }
[Serializable] public class GameOverEnvelope { public string @event; public GameOverData data; }
[Serializable] public class ErrorEnvelope { public string @event; public ErrorData data; }

[Serializable] public class OpponentInfo { public string username; public int rating; }
[Serializable] public class MoveData { public int x, y, moveNumber; }
[Serializable] public class PassData { public int moveNumber; }
[Serializable] public class GameOverData { public string reason, resignedBy; }
[Serializable] public class ErrorData { public string message; }

[Serializable] public class EmptyPayload { }
[Serializable] public class SendMovePayload { public string matchId; public int x, y, moveNumber; }
[Serializable] public class PassPayload { public string matchId; public int moveNumber; }
[Serializable] public class ResignPayload { public string matchId; }
[Serializable] public class TurnUpdateEnvelope { public string @event; public TurnUpdateData data; }
[Serializable] public class DisconnectedData     { public int reconnectWindowSeconds; }
[Serializable] public class DisconnectedEnvelope { public string @event; public DisconnectedData data; }

[Serializable]
public class TurnUpdateData
{
    public string matchId;
    public int moveNumber;
    public bool isBlackTurn;
    public long blackMainMs;
    public long whiteMainMs;
    // Đã xóa: blackPeriodsLeft, whitePeriodsLeft, blackInByoyomi, whiteInByoyomi
}

[Serializable] public class ReconnectMatchEnvelope { public string @event; public ReconnectData data; }

[Serializable]
public class ReconnectData
{
    public string matchId;
    public string color;
    public int boardSize;
    public int[] board;        // flat array: board[col*size+row] = 0/1/2
    public bool isBlackTurn;
    public int moveNumber;
    public long blackMainMs;
    public long whiteMainMs;
    public int incrementSeconds;
    public int lastMoveCol;  // -1 nếu nước cuối là pass hoặc chưa có nước nào
    public int lastMoveRow;
    public OpponentInfo opponent;
}