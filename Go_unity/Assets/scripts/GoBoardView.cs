using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Attach vào một GameObject có RectTransform trên Canvas.
/// Yêu cầu: Canvas có GraphicRaycaster + EventSystem trong scene.
/// Hỗ trợ prefab dùng SpriteRenderer lẫn Image — tự động convert.
/// </summary>
public class GoBoardView : MonoBehaviour, IPointerClickHandler
{
    // ─── Inspector Settings ───────────────────────────────────────────────────

    [Header("Board Settings")]
    [SerializeField] private int boardSize = 9;
    [SerializeField] private float padding = 40f;
    [SerializeField] private Color boardColor = new Color(0.82f, 0.65f, 0.35f, 1f);

    [Header("Line Style")]
    [SerializeField] private Color lineColor = new Color(0.18f, 0.12f, 0.04f, 1f);
    [SerializeField] private float lineThickness = 2f;

    [Header("Star Points (Hoshi)")]
    [SerializeField] private float dotRadius = 5f;

    [Header("Stone Prefabs")]
    [SerializeField] private GameObject blackStonePrefab;
    [SerializeField] private GameObject whiteStonePrefab;
    [SerializeField] private GameObject blackStoneMarkedPrefab;
    [SerializeField] private GameObject whiteStoneMarkedPrefab;

    [Range(0.7f, 1f)]
    [SerializeField] private float stoneSizeRatio = 0.92f;

    [Header("Audio")]
    [SerializeField] private SoundEventChannel sfxChannel;
    [SerializeField] private SoundData         stonePlacedSound;

    // ─── Private State ────────────────────────────────────────────────────────

    private RectTransform boardRect;
    private float cellSize;
    private float originX, originY;
    private bool isBlackTurn = true;

    private readonly Dictionary<Vector2Int, GameObject> stones = new();
    private Vector2Int? lastPlacedPos = null;
    private bool lastPlacedWasBlack = true;

    // Event
    public event Action<int, int> OnIntersectionClicked;


    // ─── Unity Lifecycle ──────────────────────────────────────────────────────

    void Awake()
    {
        boardRect = GetComponent<RectTransform>();

        var img = GetComponent<Image>() ?? gameObject.AddComponent<Image>();
        img.color = boardColor;
        img.raycastTarget = true;
    }

    IEnumerator Start()
    {
        yield return null;
        CalculateGrid();
        DrawGrid();
    }

    // ─── Click Handler ────────────────────────────────────────────────────────

    public void OnPointerClick(PointerEventData eventData)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            boardRect, eventData.position, eventData.pressEventCamera, out Vector2 localPos);

        int col = Mathf.RoundToInt((localPos.x - originX) / cellSize);
        int row = Mathf.RoundToInt((originY - localPos.y) / cellSize);

        if (col < 0 || col >= boardSize || row < 0 || row >= boardSize) return;

        OnIntersectionClicked?.Invoke(col, row);
    }

    public void RefreshLastMark(int col, int row, bool isBlack)
    {
        var key = new Vector2Int(col, row);
        if (!stones.TryGetValue(key, out var old)) return;
        Destroy(old);

        GameObject markedPrefab = isBlack ? blackStoneMarkedPrefab : whiteStoneMarkedPrefab;
        var marked = SpawnStone(markedPrefab, col, row, isBlack);
        if (marked != null)
        {
            stones[key] = marked;
            lastPlacedPos = key;
            lastPlacedWasBlack = isBlack;
        }
    }

    // ─── Grid Calculation ─────────────────────────────────────────────────────

    public void CalculateGrid()
    {
        float usable = Mathf.Min(boardRect.rect.width, boardRect.rect.height) - 2f * padding;
        cellSize = usable / (boardSize - 1);
        originX = -usable / 2f;
        originY = usable / 2f;
    }

    public Vector2 GetIntersectionPos(int col, int row)
    {
        return new Vector2(
            originX + col * cellSize,
            originY - row * cellSize
        );
    }

    // ─── Draw Grid ────────────────────────────────────────────────────────────

    void DrawGrid()
    {
        for (int col = 0; col < boardSize; col++)
            CreateLine(GetIntersectionPos(col, 0), GetIntersectionPos(col, boardSize - 1), $"VLine_{col}");

        for (int row = 0; row < boardSize; row++)
            CreateLine(GetIntersectionPos(0, row), GetIntersectionPos(boardSize - 1, row), $"HLine_{row}");

        DrawStarPoints();
    }

    void CreateLine(Vector2 start, Vector2 end, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(boardRect, false);
        var img = go.AddComponent<Image>();
        img.color = lineColor;
        img.raycastTarget = false;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        Vector2 dir = end - start;
        rt.sizeDelta = new Vector2(dir.magnitude, lineThickness);
        rt.anchoredPosition = (start + end) * 0.5f;
        rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
    }

    void DrawStarPoints()
    {
        int[] pos = boardSize switch
        {
            19 => new[] { 3, 9, 15 },
            13 => new[] { 3, 6, 9 },
            9 => new[] { 2, 4, 6 },
            _ => null
        };
        if (pos == null) return;
        foreach (int c in pos)
            foreach (int r in pos)
                CreateDot(GetIntersectionPos(c, r));
    }

    void CreateDot(Vector2 pos)
    {
        var go = new GameObject("Hoshi");
        go.transform.SetParent(boardRect, false);
        var img = go.AddComponent<Image>();
        img.color = lineColor;
        img.raycastTarget = false;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(dotRadius * 2f, dotRadius * 2f);
    }

    // ─── Stone Placement ──────────────────────────────────────────────────────

    public void PlaceStone(int col, int row, bool isBlack)
    {
        // Phát âm thanh đặt quân — raise event, không gọi AudioManager trực tiếp
        if (sfxChannel != null && stonePlacedSound != null)
            sfxChannel.RaiseEvent(stonePlacedSound);
            
        if (lastPlacedPos.HasValue)
            RevertToNormal(lastPlacedPos.Value, lastPlacedWasBlack);

        GameObject markedPrefab = isBlack ? blackStoneMarkedPrefab : whiteStoneMarkedPrefab;
        var newStone = SpawnStone(markedPrefab, col, row, isBlack);
        if (newStone == null) return;

        stones[new Vector2Int(col, row)] = newStone;
        lastPlacedPos = new Vector2Int(col, row);
        lastPlacedWasBlack = isBlack;
    }

    public void PlaceStoneStatic(int col, int row, bool isBlack)
    {
        GameObject prefab = isBlack ? blackStonePrefab : whiteStonePrefab;
        var stone = SpawnStone(prefab, col, row, isBlack);
        if (stone != null) stones[new Vector2Int(col, row)] = stone;
    }

    void RevertToNormal(Vector2Int pos, bool wasBlack)
    {
        if (!stones.TryGetValue(pos, out var old)) return;
        Destroy(old);
        GameObject normalPrefab = wasBlack ? blackStonePrefab : whiteStonePrefab;
        var normal = SpawnStone(normalPrefab, pos.x, pos.y, wasBlack);
        if (normal != null) stones[pos] = normal;
    }

    /// <summary>
    /// Spawn stone từ prefab — tự động xử lý cả SpriteRenderer lẫn Image prefab.
    ///
    /// Vấn đề: Canvas Scaler thu nhỏ Canvas scale xuống ~0.01.
    /// SpriteRenderer dùng world-space units → bị nhỏ xíu khi parented vào Canvas.
    /// Giải pháp: phát hiện SpriteRenderer, lấy sprite ra, xóa đi, gắn Image thay vào.
    /// Image dùng RectTransform (Canvas local units) → sizeDelta hoạt động đúng.
    /// </summary>
    GameObject SpawnStone(GameObject prefab, int col, int row, bool isBlack)
    {
        if (prefab == null)
        {
            Debug.LogWarning($"Prefab null ({(isBlack ? "Black" : "White")}) — dùng fallback");
            return SpawnFallback(col, row, isBlack);
        }

        var go = Instantiate(prefab, boardRect);
        go.transform.localScale = Vector3.one; // reset scale do Canvas Scaler

        // ── Xử lý SpriteRenderer → Image ──────────────────────────────────────
        // Prefab Sprite dùng SpriteRenderer (world space), không hiểu sizeDelta.
        // Giải pháp: lấy Sprite ra, thay bằng Image (Canvas space).
        var sr = go.GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            Sprite extractedSprite = sr.sprite;
            DestroyImmediate(sr); // xóa SpriteRenderer ngay lập tức

            // Thêm Image thay thế
            var img = go.GetComponent<Image>() ?? go.AddComponent<Image>();
            img.sprite = extractedSprite;
            img.preserveAspect = true;
        }

        // ── Xử lý tất cả Image con (kể cả vừa tạo) ───────────────────────────
        foreach (var img in go.GetComponentsInChildren<Image>(true))
            img.raycastTarget = false;

        // ── Áp dụng RectTransform ─────────────────────────────────────────────
        var rt = go.GetComponent<RectTransform>();
        if (rt == null) rt = go.AddComponent<RectTransform>();

        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = GetIntersectionPos(col, row);
        rt.sizeDelta = Vector2.one * (cellSize * stoneSizeRatio);

        return go;
    }

    GameObject SpawnFallback(int col, int row, bool isBlack)
    {
        var go = new GameObject($"Stone_{col}_{row}");
        go.transform.SetParent(boardRect, false);
        var img = go.AddComponent<Image>();
        img.color = isBlack ? Color.black : Color.white;
        img.raycastTarget = false;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = GetIntersectionPos(col, row);
        rt.sizeDelta = Vector2.one * (cellSize * stoneSizeRatio);
        return go;
    }

    // ─── Public API ───────────────────────────────────────────────────────────

    public void RemoveStone(int col, int row)
    {
        var key = new Vector2Int(col, row);
        if (stones.TryGetValue(key, out var go)) Destroy(go);
        stones.Remove(key);
        if (lastPlacedPos == key) lastPlacedPos = null;
    }

    public void ClearAllStones()
    {
        foreach (var go in stones.Values)
            if (go != null) Destroy(go);
        stones.Clear();
        lastPlacedPos = null;
        isBlackTurn = true;
    }

    public bool IsOccupied(int col, int row) =>
        stones.ContainsKey(new Vector2Int(col, row));

    public bool IsBlackTurn => isBlackTurn;

    /// <summary>
    /// Đặt boardSize từ GameManager — gọi trước InitNewGame() / InitFromReconnect().
    /// Nếu grid đã được render (cellSize > 0): recalculate grid để tọa độ stone đúng.
    /// Nếu chưa render (Start() chưa chạy xong): chỉ set field, CalculateGrid() tự dùng sau.
    /// </summary>
    public void SetBoardSize(int size)
    {
        if (boardSize == size) return;
        boardSize = size;
        // cellSize > 0 nghĩa là CalculateGrid() đã chạy ít nhất 1 lần
        // → cần recalculate để GetIntersectionPos() trả tọa độ đúng cho size mới
        if (cellSize > 0) CalculateGrid();
    }

    /// <summary>
    /// Đặt quân không cập nhật lastPlacedPos — dùng khi restore board từ reconnect.
    /// Dùng prefab thường (không marked) vì RefreshLastMark() sẽ xử lý nước cuối riêng.
    /// </summary>
    public void PlaceStoneRestore(int col, int row, bool isBlack)
    {
        var prefab = isBlack ? blackStonePrefab : whiteStonePrefab;
        var go = SpawnStone(prefab, col, row, isBlack);
        if (go != null) stones[new Vector2Int(col, row)] = go;
    }
}