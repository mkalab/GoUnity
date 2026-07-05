using System;
using System.Collections.Generic;
using System.Text;

/// <summary>
/// Quản lý lịch sử nước đi theo kiểu Stack (LIFO) — thuần C#, không phụ thuộc Unity.
///
/// Trách nhiệm:
///   - Push(MoveRecord)  : ghi lại sau khi GameManager apply move thành công
///   - Pop()             : trả về MoveRecord để GameManager restore state (Undo)
///   - ToSGF()           : export chuỗi SGF FF[4] tương thích KataGo / Sabaki
///
/// KHÔNG giữ BoardState — việc clone/restore là nhiệm vụ của GameManager.
/// </summary>
public class GameHistory
{
    // ─── Internal Storage ─────────────────────────────────────────────────────

    private readonly List<MoveRecord> _moves = new();

    // ─── Read-only View ───────────────────────────────────────────────────────

    /// <summary>Danh sách nước đi chỉ đọc (index 0 = nước đầu tiên).</summary>
    public IReadOnlyList<MoveRecord> Moves => _moves;

    /// <summary>Tổng số nước đi đã ghi (bao gồm cả pass).</summary>
    public int Count => _moves.Count;

    /// <summary>True nếu chưa có nước đi nào.</summary>
    public bool IsEmpty => _moves.Count == 0;

    // ─── SGF Metadata ─────────────────────────────────────────────────────────
    // Gán trước khi export — GameManager set khi khởi tạo ván mới.

    /// <summary>Kích thước bàn (9 / 13 / 19). Mặc định 19.</summary>
    public int BoardSize { get; set; } = 19;

    /// <summary>Komi — điểm bù cho trắng. Mặc định 6.5 theo luật hiện đại.</summary>
    public float Komi { get; set; } = 6.5f;

    /// <summary>Tên người chơi đen (tuỳ chọn, để trống nếu không có).</summary>
    public string BlackPlayerName { get; set; } = "";

    /// <summary>Tên người chơi trắng (tuỳ chọn).</summary>
    public string WhitePlayerName { get; set; } = "";

    /// <summary>Kết quả ván: "B+R", "W+6.5", "Void", ... (để trống nếu chưa kết thúc).</summary>
    public string Result { get; set; } = "";

    // ─── Push ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Đẩy một nước đi mới vào lịch sử.
    ///
    /// Gọi sau khi GameManager đã apply move thành công lên GameState.
    /// MoveRecord phải chứa BoardBefore + KoBoardBefore để Undo hoạt động đúng.
    /// </summary>
    /// <exception cref="ArgumentNullException">Nếu move là null.</exception>
    public void Push(MoveRecord move)
    {
        if (move == null) throw new ArgumentNullException(nameof(move));
        _moves.Add(move);
    }

    // ─── Pop ──────────────────────────────────────────────────────────────────

    /// <summary>
    /// Lấy và xoá nước đi cuối cùng khỏi lịch sử (Stack pop).
    ///
    /// GameManager dùng MoveRecord trả về để:
    ///   1. Restore GameState.Board      ← MoveRecord.BoardBefore
    ///   2. Restore GameState.KoBoard    ← MoveRecord.KoBoardBefore
    ///   3. Restore captures count       ← MoveRecord.CapturesCountBefore
    ///   4. Restore View (RemoveStone + spawn lại CapturedStones)
    ///   5. Lật lượt IsBlackTurn
    ///
    /// </summary>
    /// <returns>MoveRecord của nước đi vừa được Undo.</returns>
    /// <exception cref="InvalidOperationException">Nếu lịch sử rỗng.</exception>
    public MoveRecord Pop()
    {
        if (_moves.Count == 0)
            throw new InvalidOperationException("GameHistory is empty — nothing to undo.");

        var last = _moves[_moves.Count - 1];
        _moves.RemoveAt(_moves.Count - 1);
        return last;
    }

    /// <summary>Xem nước đi cuối cùng mà không xoá.</summary>
    public MoveRecord Peek()
    {
        if (_moves.Count == 0)
            throw new InvalidOperationException("GameHistory is empty.");
        return _moves[_moves.Count - 1];
    }

    // ─── Clear ────────────────────────────────────────────────────────────────

    /// <summary>Xoá toàn bộ lịch sử — gọi khi New Game.</summary>
    public void Clear() => _moves.Clear();

    // ─── ToSGF ────────────────────────────────────────────────────────────────

    /// <summary>
    /// Xuất chuỗi SGF theo chuẩn FF[4] — tương thích KataGo, Sabaki, GoGui.
    ///
    /// Format mẫu:
    /// <code>
    /// (;FF[4]GM[1]SZ[19]KM[6.5]PB[Black]PW[White]RE[B+R]
    /// ;B[pd];W[dp];B[pp];W[dd])
    /// </code>
    ///
    /// Tọa độ SGF: cột/hàng map sang chữ cái a–s (a=0, s=18).
    /// Pass được biểu diễn là B[] hoặc W[].
    /// </summary>
    public string ToSGF()
    {
        var sb = new StringBuilder();

        // ── Root node ─────────────────────────────────────────────────────────
        sb.Append("(;");
        sb.Append("FF[4]");          // SGF file format version
        sb.Append("GM[1]");          // Game: Go
        sb.AppendFormat("SZ[{0}]", BoardSize);
        sb.AppendFormat("KM[{0}]", FormatKomi(Komi));

        if (!string.IsNullOrEmpty(BlackPlayerName))
            sb.AppendFormat("PB[{0}]", EscapeSGF(BlackPlayerName));

        if (!string.IsNullOrEmpty(WhitePlayerName))
            sb.AppendFormat("PW[{0}]", EscapeSGF(WhitePlayerName));

        if (!string.IsNullOrEmpty(Result))
            sb.AppendFormat("RE[{0}]", EscapeSGF(Result));

        // ── Move nodes ────────────────────────────────────────────────────────
        foreach (var move in _moves)
        {
            sb.Append(';');
            string color = move.IsBlack ? "B" : "W";

            if (move.IsPass)
            {
                // Pass = property value rỗng
                sb.AppendFormat("{0}[]", color);
            }
            else
            {
                string coord = ToSGFCoord(move.Col, move.Row, BoardSize);
                sb.AppendFormat("{0}[{1}]", color, coord);
            }
        }

        sb.Append(')');
        return sb.ToString();
    }

    // ─── SGF Helpers ──────────────────────────────────────────────────────────

    /// <summary>
    /// Chuyển (col, row) → tọa độ SGF 2 ký tự (ví dụ: col=3, row=15 → "dp").
    ///
    /// SGF dùng chữ cái a–s (a=0), cột trước rồi hàng.
    /// Lưu ý: SGF row tính từ trên xuống, giống với BoardState.Row trong code này.
    /// </summary>
    private static string ToSGFCoord(int col, int row, int boardSize)
    {
        // Validate phòng khi có move record lỗi
        if (col < 0 || col >= boardSize || row < 0 || row >= boardSize)
            return "??";

        char c = (char)('a' + col);
        char r = (char)('a' + row);
        return $"{c}{r}";
    }

    /// <summary>
    /// Format komi tránh ".0" thừa khi là số nguyên (ví dụ: 7.0 → "7").
    /// KataGo chấp nhận cả hai nhưng .5 là chuẩn hơn (6.5, 7.5...).
    /// </summary>
    private static string FormatKomi(float komi)
    {
        // Nếu là x.5 → giữ 1 chữ số thập phân; nguyên → không thêm .0
        return (komi % 1.0f == 0f)
            ? ((int)komi).ToString()
            : komi.ToString("0.0#");
    }

    /// <summary>
    /// Escape ký tự đặc biệt trong SGF text value: ] và \.
    /// </summary>
    private static string EscapeSGF(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        return text.Replace("\\", "\\\\").Replace("]", "\\]");
    }

    // ─── Debug ────────────────────────────────────────────────────────────────

    /// <summary>In tóm tắt lịch sử ra string — dùng cho debug/log.</summary>
    public override string ToString()
    {
        if (_moves.Count == 0) return "GameHistory: (empty)";

        var sb = new StringBuilder();
        sb.AppendLine($"GameHistory: {_moves.Count} move(s)");

        for (int i = 0; i < _moves.Count; i++)
        {
            var m = _moves[i];
            string player = m.IsBlack ? "B" : "W";
            string action = m.IsPass
                ? "Pass"
                : $"({m.Col},{m.Row})";
            int captures = m.CapturedStones?.Count ?? 0;
            sb.AppendLine($"  [{i + 1:D3}] {player} {action}" +
                          (captures > 0 ? $"  captured={captures}" : ""));
        }

        return sb.ToString().TrimEnd();
    }
}