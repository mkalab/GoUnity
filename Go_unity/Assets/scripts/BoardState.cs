using System;
using System.Collections.Generic;

// ─── Stone Color ──────────────────────────────────────────────────────────────

public enum StoneColor { Empty = 0, Black = 1, White = 2 }

public static class StoneColorExt
{
    public static StoneColor Opponent(this StoneColor c) =>
        c == StoneColor.Black ? StoneColor.White :
        c == StoneColor.White ? StoneColor.Black : StoneColor.Empty;

    public static bool IsBlack(this StoneColor c) => c == StoneColor.Black;
    public static bool IsEmpty(this StoneColor c) => c == StoneColor.Empty;
}

// ─── Point (thay thế Vector2Int, không cần Unity) ────────────────────────────

public readonly struct Point : IEquatable<Point>
{
    public readonly int Col, Row;

    public Point(int col, int row) { Col = col; Row = row; }

    public bool Equals(Point other)           => Col == other.Col && Row == other.Row;
    public override bool Equals(object obj)   => obj is Point p && Equals(p);
    public override int  GetHashCode()        => Col * 10007 + Row;
    public override string ToString()         => $"({Col},{Row})";
    public static bool operator ==(Point a, Point b) =>  a.Equals(b);
    public static bool operator !=(Point a, Point b) => !a.Equals(b);
}

// ─── BoardState ───────────────────────────────────────────────────────────────

/// <summary>
/// Trạng thái bàn cờ thuần C# — không phụ thuộc Unity.
/// Chứa data và các phép tính group/liberty.
/// </summary>
public class BoardState
{
    // 4 hướng liền kề — dùng chung cho mọi flood fill
    public static readonly (int dc, int dr)[] Adj = { (0,-1),(0,1),(-1,0),(1,0) };

    public int Size { get; }

    private readonly StoneColor[,] _grid;

    // ─── Constructors ─────────────────────────────────────────────────────────

    public BoardState(int size)
    {
        Size  = size;
        _grid = new StoneColor[size, size];
    }

    private BoardState(int size, StoneColor[,] grid)
    {
        Size  = size;
        _grid = grid;
    }

    // ─── Get / Set ────────────────────────────────────────────────────────────

    public StoneColor Get(int col, int row) => _grid[col, row];
    public StoneColor Get(Point p)          => _grid[p.Col, p.Row];

    public void Set(int col, int row, StoneColor color) => _grid[col, row] = color;
    public void Set(Point p, StoneColor color)          => _grid[p.Col, p.Row] = color;

    public bool InBounds(int col, int row) =>
        col >= 0 && col < Size && row >= 0 && row < Size;

    public bool InBounds(Point p) => InBounds(p.Col, p.Row);

    public bool IsEmpty(int col, int row) => _grid[col, row] == StoneColor.Empty;

    // ─── Clone ────────────────────────────────────────────────────────────────

    /// <summary>Tạo bản sao độc lập — dùng để simulate nước đi.</summary>
    public BoardState Clone() => new BoardState(Size, (StoneColor[,])_grid.Clone());

    // ─── Group (flood fill) ───────────────────────────────────────────────────

    /// <summary>
    /// Lấy toàn bộ các điểm thuộc nhóm liên thông tại (col, row).
    /// Trả về rỗng nếu ô đó trống.
    /// </summary>
    public HashSet<Point> GetGroup(int col, int row)
    {
        var color = Get(col, row);
        if (color == StoneColor.Empty) return new HashSet<Point>();

        var group = new HashSet<Point>();
        var queue = new Queue<Point>();
        Enqueue(new Point(col, row));

        while (queue.Count > 0)
        {
            var p = queue.Dequeue();
            foreach (var (dc, dr) in Adj)
            {
                var next = new Point(p.Col + dc, p.Row + dr);
                if (!InBounds(next))       continue;
                if (group.Contains(next))  continue;
                if (Get(next) != color)    continue;
                Enqueue(next);
            }
        }

        return group;

        void Enqueue(Point p) { group.Add(p); queue.Enqueue(p); }
    }

    public HashSet<Point> GetGroup(Point p) => GetGroup(p.Col, p.Row);

    // ─── Liberties ────────────────────────────────────────────────────────────

    /// <summary>Tập hợp các ô trống liền kề nhóm (liberties).</summary>
    public HashSet<Point> GetLiberties(HashSet<Point> group)
    {
        var libs = new HashSet<Point>();
        foreach (var p in group)
            foreach (var (dc, dr) in Adj)
            {
                var next = new Point(p.Col + dc, p.Row + dr);
                if (InBounds(next) && Get(next) == StoneColor.Empty)
                    libs.Add(next);
            }
        return libs;
    }

    public int CountLiberties(HashSet<Point> group) => GetLiberties(group).Count;

    // ─── Equality (dùng cho Ko check) ────────────────────────────────────────

    /// <summary>
    /// So sánh nội dung bàn cờ — dùng để kiểm tra ko.
    /// (Không override Equals vì BoardState là class mutable.)
    /// </summary>
    public bool ContentEquals(BoardState other)
    {
        if (other == null || Size != other.Size) return false;
        for (int c = 0; c < Size; c++)
            for (int r = 0; r < Size; r++)
                if (_grid[c, r] != other._grid[c, r]) return false;
        return true;
    }
}