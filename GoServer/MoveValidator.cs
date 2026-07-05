using System.Collections.Generic;

/// <summary>
/// Kiểm tra tính hợp lệ của nước đi — stateless, thuần C#.
///
/// Không giữ state, nhận BoardState làm tham số.
/// Dễ test bằng NUnit mà không cần chạy Unity.
/// </summary>
public static class MoveValidator
{
    // ─── Entry Point ──────────────────────────────────────────────────────────

    /// <summary>
    /// Kiểm tra nước đi tại (col, row) có hợp lệ không.
    /// Gộp tất cả rule: bounds, occupied, suicide, ko.
    /// </summary>
    /// <param name="current">Trạng thái bàn cờ hiện tại</param>
    /// <param name="koBoardState">Trạng thái bàn trước đó (null nếu chưa có)</param>
    /// <param name="col">Cột</param>
    /// <param name="row">Hàng</param>
    /// <param name="isBlack">Lượt của đen hay trắng</param>
    /// <param name="reason">Lý do không hợp lệ (để debug/UI)</param>
    public static bool IsValidMove(
        BoardState  current,
        BoardState  koBoardState,
        int         col,
        int         row,
        bool        isBlack,
        out string  reason)
    {
        // Rule 1: Nằm trong bàn
        if (!current.InBounds(col, row))
        {
            reason = "Out of bounds";
            return false;
        }

        // Rule 2: Ô phải trống
        if (!current.IsEmpty(col, row))
        {
            reason = "Occupied";
            return false;
        }

        // Rule 3: Không được suicide
        if (IsSuicide(current, col, row, isBlack))
        {
            reason = "Suicide";
            return false;
        }

        // Rule 4: Không vi phạm Ko
        if (koBoardState != null && ViolatesKo(current, koBoardState, col, row, isBlack))
        {
            reason = "Ko";
            return false;
        }

        reason = null;
        return true;
    }

    // Overload không cần reason (dùng khi không cần hiển thị lý do)
    public static bool IsValidMove(
        BoardState current, BoardState koBoardState,
        int col, int row, bool isBlack)
        => IsValidMove(current, koBoardState, col, row, isBlack, out _);

    // ─── Suicide Check ────────────────────────────────────────────────────────

    /// <summary>
    /// Suicide = đặt quân xuống mà nhóm đó có 0 liberty SAU KHI đã bắt quân đối phương.
    ///
    /// Ví dụ KHÔNG phải suicide: đặt vào ô bị bao vây nhưng bắt được nhóm đối phương
    /// → nhóm đó mở ra liberty cho quân vừa đặt.
    /// </summary>
    public static bool IsSuicide(BoardState state, int col, int row, bool isBlack)
    {
        var color    = isBlack ? StoneColor.Black : StoneColor.White;
        var opponent = color.Opponent();

        var sim = state.Clone();
        sim.Set(col, row, color);

        // Simulate bắt quân đối phương trước
        bool anyCaptured = false;
        foreach (var (dc, dr) in BoardState.Adj)
        {
            int nc = col + dc, nr = row + dr;
            if (!sim.InBounds(nc, nr))         continue;
            if (sim.Get(nc, nr) != opponent)   continue;

            var oppGroup = sim.GetGroup(nc, nr);
            if (sim.CountLiberties(oppGroup) == 0)
            {
                foreach (var p in oppGroup) sim.Set(p, StoneColor.Empty);
                anyCaptured = true;
            }
        }

        // Nếu bắt được quân → không phải suicide (đã mở liberty)
        if (anyCaptured) return false;

        // Kiểm tra nhóm của quân vừa đặt
        var ownGroup = sim.GetGroup(col, row);
        return sim.CountLiberties(ownGroup) == 0;
    }

    // ─── Ko Check ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Ko = sau khi đặt quân + bắt quân, board mới trùng với board trước đó.
    /// </summary>
    public static bool ViolatesKo(
        BoardState current, BoardState koBoardState,
        int col, int row, bool isBlack)
    {
        var result = SimulateMove(current, col, row, isBlack);
        return result.ContentEquals(koBoardState);
    }

    // ─── Simulate Move ────────────────────────────────────────────────────────

    /// <summary>
    /// Simulate đặt quân + bắt quân đối phương.
    /// Trả về BoardState mới (không thay đổi state gốc).
    ///
    /// Dùng bởi:
    ///   - ViolatesKo (so sánh với koBoardState)
    ///   - GameManager.ApplyMove (lấy state mới để lưu)
    /// </summary>
    public static BoardState SimulateMove(BoardState state, int col, int row, bool isBlack)
    {
        var color    = isBlack ? StoneColor.Black : StoneColor.White;
        var opponent = color.Opponent();

        var next = state.Clone();
        next.Set(col, row, color);

        // Bắt quân đối phương không còn liberty
        foreach (var (dc, dr) in BoardState.Adj)
        {
            int nc = col + dc, nr = row + dr;
            if (!next.InBounds(nc, nr))        continue;
            if (next.Get(nc, nr) != opponent)  continue;

            var group = next.GetGroup(nc, nr);
            if (next.CountLiberties(group) == 0)
                foreach (var p in group) next.Set(p, StoneColor.Empty);
        }

        return next;
    }

    // ─── Count Captures ───────────────────────────────────────────────────────

    /// <summary>
    /// Số quân đối phương bị bắt khi đặt tại (col, row).
    /// Dùng bởi GameManager để cộng điểm capture.
    /// </summary>
    public static int CountCaptures(BoardState state, int col, int row, bool isBlack)
    {
        var opponent = isBlack ? StoneColor.White : StoneColor.Black;
        var color    = isBlack ? StoneColor.Black : StoneColor.White;

        var sim = state.Clone();
        sim.Set(col, row, color);

        int total = 0;
        var counted = new HashSet<Point>(); // tránh đếm trùng

        foreach (var (dc, dr) in BoardState.Adj)
        {
            int nc = col + dc, nr = row + dr;
            if (!sim.InBounds(nc, nr))       continue;
            if (sim.Get(nc, nr) != opponent) continue;

            var p = new Point(nc, nr);
            if (counted.Contains(p)) continue; // đã thuộc nhóm đã xét

            var group = sim.GetGroup(nc, nr);
            if (sim.CountLiberties(group) == 0)
            {
                total += group.Count;
                foreach (var gp in group)
                {
                    sim.Set(gp, StoneColor.Empty);
                    counted.Add(gp);
                }
            }
        }

        return total;
    }

    // ─── Captured Groups (danh sách để GameManager xóa trên View) ────────────

    /// <summary>
    /// Trả về danh sách các nhóm bị bắt khi đặt tại (col, row).
    /// GameManager dùng để gọi GoBoardView.RemoveStone cho từng ô.
    /// </summary>
    public static List<HashSet<Point>> GetCapturedGroups(
        BoardState state, int col, int row, bool isBlack)
    {
        var opponent = isBlack ? StoneColor.White : StoneColor.Black;
        var color    = isBlack ? StoneColor.Black : StoneColor.White;

        var sim     = state.Clone();
        sim.Set(col, row, color);

        var result  = new List<HashSet<Point>>();
        var visited = new HashSet<Point>();

        foreach (var (dc, dr) in BoardState.Adj)
        {
            int nc = col + dc, nr = row + dr;
            if (!sim.InBounds(nc, nr))       continue;
            if (sim.Get(nc, nr) != opponent) continue;

            var p = new Point(nc, nr);
            if (visited.Contains(p)) continue;

            var group = sim.GetGroup(nc, nr);
            foreach (var gp in group) visited.Add(gp);

            if (sim.CountLiberties(group) == 0)
            {
                foreach (var gp in group) sim.Set(gp, StoneColor.Empty);
                result.Add(group);
            }
        }

        return result;
    }
}