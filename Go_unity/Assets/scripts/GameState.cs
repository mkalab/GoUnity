using System.Collections.Generic;

/// <summary>
/// Toàn bộ trạng thái một ván cờ — thuần C#, không có Unity.
/// GameManager sở hữu và cập nhật object này.
/// </summary>
public class GameState
{
    public BoardState Board;
    public BoardState KoBoard;       // board trước nước vừa đi (ko detection)
    public bool IsBlackTurn;
    public int BlackCaptures; // số quân trắng bị đen bắt
    public int WhiteCaptures; // số quân đen bị trắng bắt
    public int ConsecutivePasses;
    public bool IsGameOver;
    public float Komi;
    // public List<MoveRecord> History = new();
}

/// <summary>
/// Lưu đủ thông tin để Undo một nước đi.
/// </summary>
public class MoveRecord
{
    public int Col, Row;
    public bool IsBlack;
    public bool IsPass;

    // Snapshot trước khi đi — để restore khi Undo
    public BoardState BoardBefore;
    public BoardState KoBoardBefore;
    public int CapturesCountBefore; // captures của người vừa đi

    // Danh sách quân bị bắt — để restore lên View khi Undo
    public List<Point> CapturedStones;
}