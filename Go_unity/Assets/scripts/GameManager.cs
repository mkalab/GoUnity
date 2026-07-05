using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GoBoardView boardView;
    [SerializeField] private UIController uiController;

    [Header("Game Settings")]
    [SerializeField] private int boardSize = 9;
    [SerializeField] private float komi = 6.5f;

    [Header("Match Info (tuỳ chọn)")]
    [SerializeField] private MatchData matchData;

    private GameState _state;
    private GameHistory _history;

    private bool IsOnlineMatch => GameSession.CurrentMatch != null;
    private string MyColor => GameSession.CurrentMatch?.color;

    // ── Timer state — GoQuest style ──────────────────────────────────────
    private double _blackMainMs;
    private double _whiteMainMs;
    // IncrementMs không cần giữ local vì chỉ server cộng — client đọc lại từ turn_update

    private bool _player1IsBlack = true;

    // ── Lifecycle ────────────────────────────────────────────────────────

    void OnEnable()
    {
        if (boardView != null)
            boardView.OnIntersectionClicked += HandleIntersectionClicked;

        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnOpponentMove += HandleOpponentMove;
            NetworkManager.Instance.OnOpponentPass += HandleOpponentPass;
            NetworkManager.Instance.OnGameOver += HandleServerGameOver;
            NetworkManager.Instance.OnTurnUpdate += HandleTurnUpdate;

            NetworkManager.Instance.OnReconnectMatch += HandleReconnectMatch;
            NetworkManager.Instance.OnOpponentDisconnected += HandleOpponentDisconnected;
            NetworkManager.Instance.OnOpponentReconnected += HandleOpponentReconnected;
        }
    }

    void OnDisable()
    {
        if (boardView != null)
            boardView.OnIntersectionClicked -= HandleIntersectionClicked;

        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnOpponentMove -= HandleOpponentMove;
            NetworkManager.Instance.OnOpponentPass -= HandleOpponentPass;
            NetworkManager.Instance.OnGameOver -= HandleServerGameOver;
            NetworkManager.Instance.OnTurnUpdate -= HandleTurnUpdate;

            NetworkManager.Instance.OnReconnectMatch -= HandleReconnectMatch;
            NetworkManager.Instance.OnOpponentDisconnected -= HandleOpponentDisconnected;
            NetworkManager.Instance.OnOpponentReconnected -= HandleOpponentReconnected;
        }
    }

    IEnumerator Start()
    {
        // if (boardView == null)
        // {
        //     Debug.LogError("[GameManager] boardView chưa được gán trên Inspector!");
        //     return;
        // }

        if (IsOnlineMatch)
        {
            var match = GameSession.CurrentMatch;
            matchData = BuildMatchDataFromSession(match);
            boardSize = match.boardSize;
            NavigationManager.Instance.LockBack();

            // Player1 (panel trái/dưới) luôn là "tôi" — màu phụ thuộc server assign
            _player1IsBlack = (MyColor == "black");

            // Khởi tạo đồng hồ từ dữ liệu server gửi trong match_found
            _blackMainMs = _whiteMainMs = match.time.mainTimeSeconds * 1000.0;

            // Undo và New Game vô nghĩa trong trận online — khoá UI
            uiController?.SetUndoButtonInteractable(false);
            // uiController?.SetNewGameInteractable(false);
        }

        // Đợi GoBoardView.Start() coroutine chạy xong CalculateGrid() ở frame 2.
        // Nếu không yield, cellSize = 0 → PlaceStoneRestore/PlaceStoneStatic spawn tại (0,0).
        yield return null;

        // Đồng bộ boardSize cho GoBoardView trước khi init board.
        // GoBoardView.boardSize là Inspector field riêng — nếu set sai trong Inspector
        // thì grid vẽ sai kích thước, click tọa độ sai. SetBoardSize() fix điều này.
        // Gọi ở đây thay vì trong InitNewGame/InitFromReconnect để đảm bảo chạy 1 lần duy nhất.
        boardView.SetBoardSize(boardSize);

        if (GameSession.PendingReconnect != null)
        {
            var r = GameSession.PendingReconnect;
            GameSession.PendingReconnect = null;
            // Override timer với giá trị thực tế từ server (không dùng mainTimeSeconds)
            _blackMainMs = r.blackMainMs;
            _whiteMainMs = r.whiteMainMs;
            InitFromReconnect(r);
        }
        else
        {
            InitNewGame();
        }

        uiController?.Init(this);

        var me       = _player1IsBlack ? matchData?.blackPlayer : matchData?.whitePlayer;
        var opponent = _player1IsBlack ? matchData?.whitePlayer : matchData?.blackPlayer;
        uiController?.SetPlayerPanels(me, opponent);
    }

    void Update()
    {
        if (!IsOnlineMatch || _state == null || _state.IsGameOver) return;

        // Đếm lùi mượt phía client — chỉ là hiển thị, server mới là nguồn chân lý hết giờ
        double deltaMs = Time.deltaTime * 1000.0;
        if (_state.IsBlackTurn)
            _blackMainMs = System.Math.Max(0, _blackMainMs - deltaMs);
        else
            _whiteMainMs = System.Math.Max(0, _whiteMainMs - deltaMs);

        uiController?.UpdateTimers(_blackMainMs, _whiteMainMs, _player1IsBlack);
    }

    void OnDestroy()
    {
        NavigationManager.Instance?.UnlockBack();
        GameSession.CurrentMatch = null;

        if (boardView != null)
            boardView.OnIntersectionClicked -= HandleIntersectionClicked;
    }

    // ── Match setup ──────────────────────────────────────────────────────

    private MatchData BuildMatchDataFromSession(MatchFoundData match)
    {
        bool iAmBlack = match.color == "black";

        var me = new PlayerData
        {
            name = AccountManager.Instance.Profile?.username ?? "Tôi",
            rating = AccountManager.Instance.Profile?.rating ?? 1500,
            isBlack = iAmBlack,
        };
        var opponent = new PlayerData
        {
            name = match.opponent.username,
            rating = match.opponent.rating,
            isBlack = !iAmBlack,
        };

        // matchData.blackPlayer/whitePlayer vẫn giữ để GameHistory.ToSGF() dùng tên đúng màu
        return new MatchData
        {
            blackPlayer = iAmBlack ? me : opponent,
            whitePlayer = iAmBlack ? opponent : me,
        };
    }

    // ── Init ─────────────────────────────────────────────────────────────

    public void InitNewGame()
    {
        if (IsOnlineMatch && _state != null)
        {
            Debug.Log("[GameManager] Không thể New Game trong trận online.");
            return;
        }

        _state = new GameState
        {
            Board = new BoardState(boardSize),
            KoBoard = null,
            IsBlackTurn = true,
            BlackCaptures = 0,
            WhiteCaptures = 0,
            ConsecutivePasses = 0,
            IsGameOver = false,
            Komi = komi,
        };

        _history = new GameHistory
        {
            BoardSize = boardSize,
            Komi = komi,
            BlackPlayerName = matchData?.blackPlayer?.name ?? "Black",
            WhitePlayerName = matchData?.whitePlayer?.name ?? "White",
        };

        boardView.ClearAllStones();
        uiController?.ResetForNewGame(_state.IsBlackTurn, _state.BlackCaptures, _state.WhiteCaptures, _player1IsBlack);

        Debug.Log($"[GameManager] New game — {boardSize}x{boardSize}, komi={komi}");
    }

    // ── Click — người chơi local bấm bàn cờ ─────────────────────────────

    private void HandleIntersectionClicked(int col, int row)
    {
        if (_state.IsGameOver) return;

        bool isBlack = _state.IsBlackTurn;

        if (IsOnlineMatch)
        {
            bool myTurnIsBlack = MyColor == "black";
            if (isBlack != myTurnIsBlack)
            {
                // uiController?.ShowInvalidMove("Chưa đến lượt bạn!");
                return;
            }
        }

        if (!MoveValidator.IsValidMove(_state.Board, _state.KoBoard, col, row, isBlack, out string reason))
        {
            // uiController?.ShowInvalidMove(reason);
            return;
        }

        ApplyMove(col, row, isBlack);

        if (IsOnlineMatch)
            NetworkManager.Instance.SendMove(col, row, _history.Count);
    }

    // ── Nhận nước đi từ đối thủ ──────────────────────────────────────────

    private void HandleOpponentMove(int col, int row, int moveNumber)
    {
        if (_state == null || _state.IsGameOver) return;
        bool isBlack = _state.IsBlackTurn;

        // KHÔNG reject move của đối thủ dù client validate thất bại.
        // Server đã validate trước khi relay — nếu client reject sẽ gây desync board.
        // Chỉ log warning để debug, luôn apply theo server.
        if (!MoveValidator.IsValidMove(_state.Board, _state.KoBoard, col, row, isBlack, out string reason))
            Debug.LogWarning($"[GameManager] Desync warning — nước đối thủ ({col},{row}) invalid cục bộ: {reason}. Apply theo server.");

        ApplyMove(col, row, isBlack);
    }

    // ── Logic apply move — dùng chung cho cả local-click và remote ───────

    private void ApplyMove(int col, int row, bool isBlack)
    {
        var record = new MoveRecord
        {
            Col = col,
            Row = row,
            IsBlack = isBlack,
            IsPass = false,
            BoardBefore = _state.Board.Clone(),
            KoBoardBefore = _state.KoBoard,
            CapturesCountBefore = isBlack ? _state.BlackCaptures : _state.WhiteCaptures,
            CapturedStones = new List<Point>(),
        };

        var capturedGroups = MoveValidator.GetCapturedGroups(_state.Board, col, row, isBlack);
        foreach (var group in capturedGroups)
            foreach (var p in group)
                record.CapturedStones.Add(p);

        _state.KoBoard = _state.Board.Clone();
        _state.Board = MoveValidator.SimulateMove(_state.Board, col, row, isBlack);
        int captured = record.CapturedStones.Count;
        if (isBlack) _state.BlackCaptures += captured;
        else _state.WhiteCaptures += captured;
        _state.ConsecutivePasses = 0;
        _state.IsBlackTurn = !isBlack;

        _history.Push(record);

        foreach (var p in record.CapturedStones)
            boardView.RemoveStone(p.Col, p.Row);
        boardView.PlaceStone(col, row, isBlack);

        uiController?.RefreshGameStatus(_state.IsBlackTurn, _state.BlackCaptures, _state.WhiteCaptures, _player1IsBlack);

        Debug.Log($"[GameManager] {(isBlack ? "B" : "W")} ({col},{row})" +
                  (captured > 0 ? $" cap={captured}" : ""));
    }

    // ── Nhận cập nhật đồng hồ từ server (nguồn chân lý) ─────────────────

    private void HandleTurnUpdate(TurnUpdateData t)
    {
        // Sync lại giờ từ server sau mỗi nước đi (bao gồm cả phần increment đã cộng)
        _blackMainMs = t.blackMainMs;
        _whiteMainMs = t.whiteMainMs;

        // Cập nhật timer UI ngay lập tức (không đợi Update frame kế)
        uiController?.UpdateTimers(_blackMainMs, _whiteMainMs, _player1IsBlack);
    }

    // ── Pass ─────────────────────────────────────────────────────────────

    public void HandlePass()
    {
        if (_state.IsGameOver) return;

        bool isBlack = _state.IsBlackTurn;

        if (IsOnlineMatch)
        {
            bool myTurnIsBlack = MyColor == "black";
            if (isBlack != myTurnIsBlack)
            {
                // uiController?.ShowInvalidMove("Chưa đến lượt bạn!");
                return;
            }
        }

        ApplyPass(isBlack);

        if (IsOnlineMatch)
            NetworkManager.Instance.SendPass(_history.Count);
    }

    private void HandleOpponentPass(int moveNumber)
    {
        if (_state == null || _state.IsGameOver) return;
        ApplyPass(_state.IsBlackTurn);
    }

    private void ApplyPass(bool isBlack)
    {
        var record = new MoveRecord
        {
            IsBlack = isBlack,
            IsPass = true,
            BoardBefore = _state.Board.Clone(),
            KoBoardBefore = _state.KoBoard,
            CapturesCountBefore = isBlack ? _state.BlackCaptures : _state.WhiteCaptures,
            CapturedStones = new List<Point>(),
        };

        _state.KoBoard = null;
        _state.ConsecutivePasses++;
        _state.IsBlackTurn = !isBlack;

        _history.Push(record);

        uiController?.RefreshGameStatus(_state.IsBlackTurn, _state.BlackCaptures, _state.WhiteCaptures, _player1IsBlack);

        Debug.Log($"[GameManager] {(isBlack ? "B" : "W")} Pass ({_state.ConsecutivePasses})");

        // Online: chờ server xác nhận game_over, không tự kết thúc tránh lệch state
        if (_state.ConsecutivePasses >= 2 && !IsOnlineMatch)
            EndGame("Double pass");
    }

    // ── Resign ───────────────────────────────────────────────────────────

    public void HandleResign()
    {
        if (_state == null || _state.IsGameOver) return;

        if (IsOnlineMatch)
        {
            NetworkManager.Instance.SendResign();
            // Không gọi EndGame — chờ server broadcast "game_over" cho cả 2 bên
        }
        else
        {
            EndGame(_state.IsBlackTurn ? "W+R" : "B+R");
        }
    }

    private void HandleServerGameOver(string reason) => EndGame(reason);

    // ── Undo (chỉ local hotseat) ─────────────────────────────────────────

    public void HandleUndo()
    {
        if (IsOnlineMatch)
        {
            Debug.Log("[GameManager] Không thể Undo trong trận online.");
            return;
        }

        if (_history.IsEmpty) { Debug.Log("[GameManager] Nothing to undo."); return; }

        var record = _history.Pop();

        _state.Board = record.BoardBefore;
        _state.KoBoard = record.KoBoardBefore;
        _state.IsBlackTurn = record.IsBlack;
        _state.ConsecutivePasses = 0;
        _state.IsGameOver = false;

        if (record.IsBlack) _state.BlackCaptures = record.CapturesCountBefore;
        else _state.WhiteCaptures = record.CapturesCountBefore;

        if (!record.IsPass)
        {
            boardView.RemoveStone(record.Col, record.Row);
            bool capturedWasBlack = !record.IsBlack;
            foreach (var p in record.CapturedStones)
                boardView.PlaceStone(p.Col, p.Row, capturedWasBlack);

            if (!_history.IsEmpty)
            {
                var prev = _history.Peek();
                if (!prev.IsPass)
                    boardView.RefreshLastMark(prev.Col, prev.Row, prev.IsBlack);
            }
        }

        uiController?.RefreshGameStatus(_state.IsBlackTurn, _state.BlackCaptures, _state.WhiteCaptures, _player1IsBlack);
        uiController?.SetUndoButtonInteractable(!_history.IsEmpty);

        Debug.Log($"[GameManager] Undo — lượt trả về {(record.IsBlack ? "Black" : "White")}");
    }

    private void InitFromReconnect(ReconnectData r)
    {
        _state = new GameState
        {
            Board = new BoardState(boardSize),
            KoBoard = null,
            IsBlackTurn = r.isBlackTurn,
            BlackCaptures = 0,
            WhiteCaptures = 0,
            ConsecutivePasses = 0,
            IsGameOver = false,
            Komi = komi,
        };

        _history = new GameHistory
        {
            BoardSize = boardSize,
            Komi = komi,
            BlackPlayerName = matchData?.blackPlayer?.name ?? "Black",
            WhitePlayerName = matchData?.whitePlayer?.name ?? "White",
        };

        boardView.ClearAllStones();

        // Restore tất cả quân cờ từ flat array
        for (int col = 0; col < boardSize; col++)
            for (int row = 0; row < boardSize; row++)
            {
                int v = r.board[col * boardSize + row];
                if (v == 0) continue;
                bool isBlack = v == 1;
                _state.Board.Set(col, row, isBlack ? StoneColor.Black : StoneColor.White);
                boardView.PlaceStoneRestore(col, row, isBlack); // đặt không mark
            }

        // Mark nước cuối nếu có (lastMoveCol = -1 nghĩa là pass hoặc chưa có nước nào)
        if (r.lastMoveCol >= 0)
            boardView.RefreshLastMark(r.lastMoveCol, r.lastMoveRow, !r.isBlackTurn);

        uiController?.ResetForNewGame(_state.IsBlackTurn, _state.BlackCaptures, _state.WhiteCaptures, _player1IsBlack);
        uiController?.UpdateTimers(_blackMainMs, _whiteMainMs, _player1IsBlack);
        Debug.Log($"[GameManager] Reconnect restored — {boardSize}x{boardSize}, " +
                  $"move #{r.moveNumber}, lượt: {(r.isBlackTurn ? "Black" : "White")}");
    }

    // ── WS drop giữa ván (app vẫn đang chạy, NetworkManager tự reconnect) ──────
    private void HandleReconnectMatch(ReconnectData data)
    {
        GameSession.CurrentMatch = new MatchFoundData
        {
            matchId = data.matchId,
            color = data.color,
            boardSize = data.boardSize,
            opponent = data.opponent,
            time = new TimeConfig { incrementSeconds = data.incrementSeconds }
        };

        boardSize = data.boardSize;
        _player1IsBlack = (data.color == "black");
        _blackMainMs = data.blackMainMs;
        _whiteMainMs = data.whiteMainMs;

        _state = new GameState
        {
            Board = RebuildBoard(data.board, data.boardSize),
            IsBlackTurn = data.isBlackTurn,
            IsGameOver = false,
            Komi = komi,
        };
        _history = new GameHistory { BoardSize = data.boardSize, Komi = komi };

        // Đồng bộ boardSize cho GoBoardView trước khi restore stones.
        // HandleReconnectMatch chạy mid-game (GoBoardView đã initialized), SetBoardSize
        // sẽ recalculate grid nếu size khác → GetIntersectionPos() trả tọa độ đúng.
        boardView.SetBoardSize(data.boardSize);
        boardView.ClearAllStones();
        for (int c = 0; c < data.boardSize; c++)
            for (int r = 0; r < data.boardSize; r++)
            {
                var color = _state.Board.Get(c, r);
                if (color != StoneColor.Empty)
                    boardView.PlaceStoneStatic(c, r, color == StoneColor.Black);
            }
        if (data.lastMoveCol >= 0)
            boardView.RefreshLastMark(data.lastMoveCol, data.lastMoveRow,
                _state.Board.Get(data.lastMoveCol, data.lastMoveRow) == StoneColor.Black);

        uiController?.RefreshGameStatus(_state.IsBlackTurn, _state.BlackCaptures, _state.WhiteCaptures, _player1IsBlack);
        NavigationManager.Instance.LockBack();
    }

    // private void HandleReconnectFromNetwork(ReconnectData data)
    // {
    //     if (!IsOnlineMatch) return;

    //     // WS vừa reconnect và server gửi lại toàn bộ state — restore lại board
    //     _blackMainMs = data.blackMainMs;
    //     _whiteMainMs = data.whiteMainMs;
    //     InitFromReconnect(data);
    //     Debug.Log("[GameManager] WS reconnect mid-game — board restored.");
    // }

    private BoardState RebuildBoard(int[] flat, int size)
    {
        var b = new BoardState(size);
        for (int c = 0; c < size; c++)
            for (int r = 0; r < size; r++)
                b.Set(c, r, (StoneColor)flat[c * size + r]);
        return b;
    }

    // ── Opponent disconnect/reconnect ──────────────────────────────────────────

    private void HandleOpponentDisconnected(int reconnectWindowSeconds)
    {
        // TODO: hiện UI "Đang chờ đối thủ kết nối lại (30s)..."
         Debug.Log($"[GameManager] Đối thủ mất kết nối — chờ tối đa {reconnectWindowSeconds}s.");
        // uiController?.ShowInvalidMove("Đối thủ mất kết nối, đang chờ...");
    }

    private void HandleOpponentReconnected()
    {
        // TODO: ẩn UI chờ
        Debug.Log("[GameManager] Đối thủ đã kết nối lại.");
    }

    // ── End Game ─────────────────────────────────────────────────────────

    private void EndGame(string result)
    {
        _state.IsGameOver = true;
        _history.Result = result;

        NavigationManager.Instance.UnlockBack();
        uiController?.ShowGameOver(result);

        Debug.Log($"[GameManager] Game Over: {result}");
    }

    // ── Export SGF ───────────────────────────────────────────────────────

    public void ExportSGF()
    {
        string sgf = _history.ToSGF();
        Debug.Log("[GameManager] SGF:\n" + sgf);
#if UNITY_EDITOR || UNITY_STANDALONE
        GUIUtility.systemCopyBuffer = sgf;
#endif
    }
}