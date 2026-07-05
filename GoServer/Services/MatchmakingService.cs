using GoServer.Models;

namespace GoServer.Services;

public class MatchmakingService
{
    private readonly List<QueueEntry> _queue = [];
    private readonly object _lock = new();
    private readonly Dictionary<string, ActiveMatch> _matches = [];

    public bool Enqueue(QueueEntry entry)
    {
        lock (_lock)
        {
            if (_queue.Any(e => e.UserId == entry.UserId)) return false;
            _queue.Add(entry);
            return true;
        }
    }

    public void Dequeue(Guid userId)
    {
        lock (_lock) { _queue.RemoveAll(e => e.UserId == userId); }
    }

    // Chỉ ghép 2 người CÙNG board size — FIFO trong nhóm đó
    public bool TryMatch(int boardSize, out (QueueEntry P1, QueueEntry P2)? result)
    {
        lock (_lock)
        {
            result = null;
            var candidates = _queue.Where(e => e.BoardSize == boardSize).Take(2).ToList();
            if (candidates.Count < 2) return false;

            foreach (var c in candidates) _queue.Remove(c);
            result = (candidates[0], candidates[1]);
            return true;
        }
    }

    public int QueueCount(int boardSize)
    {
        lock (_lock) return _queue.Count(e => e.BoardSize == boardSize);
    }

    public void AddMatch(ActiveMatch match) => _matches[match.MatchId] = match;
    public ActiveMatch? GetMatch(string id) => _matches.TryGetValue(id, out var m) ? m : null;
    public void RemoveMatch(string id) => _matches.Remove(id);
}