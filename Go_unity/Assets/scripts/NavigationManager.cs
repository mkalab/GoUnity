using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Quản lý điều hướng giữa các scene theo kiểu "back stack" (giống Activity stack của Android).
/// Đặt trên 1 GameObject duy nhất trong scene đầu (cùng GameObject với AccountManager/NetworkManager),
/// DontDestroyOnLoad.
///
/// Cách dùng:
///   - Thay vì gọi SceneManager.LoadScene trực tiếp, gọi NavigationManager.Instance.NavigateTo(SceneId.X)
///     để scene hiện tại được đẩy vào lịch sử trước khi chuyển.
///   - Gọi NavigationManager.Instance.GoBack() (từ nút Back UI, phím back Android, hoặc vuốt cạnh)
///     để quay lại scene trước đó trong lịch sử.
///   - Gọi LockBack() khi vào trạng thái không được phép back (vd. đang chơi 1 trận đã ghép),
///     UnlockBack() khi thoát trạng thái đó. Lock LUÔN được reset về false mỗi khi có scene mới
///     load xong — tránh tình trạng "khoá treo" nếu nơi gọi quên UnlockBack trước khi rời scene.
/// </summary>
public class NavigationManager : MonoBehaviour
{
    public static NavigationManager Instance { get; private set; }

    private readonly Stack<SceneId> _history = new();
    private SceneId _currentScene;
    private bool _loadingInternally;

    /// <summary>True khi back (nút điều hướng / nút UI / vuốt cạnh) đang bị khoá.</summary>
    public bool IsBackLocked { get; private set; }

    /// <summary>True nếu còn scene trước đó trong lịch sử VÀ không bị khoá.</summary>
    public bool CanGoBack => !IsBackLocked && _history.Count > 0;

    /// <summary>Bắn ra khi có người cố back lúc đang bị khoá — UI có thể lắng nghe để hiện toast.</summary>
    public event Action OnBackBlocked;

    /// <summary>
    /// Bắn ra mỗi khi IsBackLocked thay đổi (true/false) — UI (vd. nút Back) lắng nghe để
    /// tự ẩn/hiện theo trạng thái khoá, thay vì chỉ đọc 1 lần lúc Start().
    /// </summary>
    public event Action<bool> OnBackLockChanged;

    void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        if (Enum.TryParse(SceneManager.GetActiveScene().name, out SceneId current))
            _currentScene = current;

        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    void OnDestroy()
    {
        if (Instance == this)
            SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // KHÔNG gọi UnlockBack() ở đây.
        // Lý do: sceneLoaded có thể fire sau Start() của các MonoBehaviour trong scene mới.
        // Nếu GameManager.Start() đã gọi LockBack(), UnlockBack() ở đây sẽ undo ngay lập tức
        // khiến nút Back hiện lên trong game scene dù đang chơi online.
        // GameManager.EndGame() và GameManager.OnDestroy() đã gọi UnlockBack() đúng chỗ rồi.

        if (!_loadingInternally)
            Debug.LogWarning($"[NavigationManager] Scene '{scene.name}' được load không qua " +
                              "NavigateTo/GoBack — lịch sử back có thể không chính xác.");

        if (Enum.TryParse(scene.name, out SceneId loaded))
            _currentScene = loaded;

        _loadingInternally = false;
    }

    // ─── Public API ───────────────────────────────────────────────────────────

    /// <summary>Chuyển sang scene mới, đẩy scene hiện tại vào lịch sử để có thể back lại.</summary>
    public void NavigateTo(SceneId target)
    {
        _history.Push(_currentScene);
        _loadingInternally = true;
        SceneManager.LoadScene(target.ToString());
    }

    /// <summary>
    /// Chuyển sang scene mới, nhưng đẩy <paramref name="backTarget"/> vào lịch sử thay vì scene
    /// hiện tại. Dùng khi scene hiện tại không phải là điểm back hợp lý — ví dụ: từ màn hình
    /// "đang chờ ghép trận" nhảy vào ván đấu, back lúc này nên về thẳng ChooseSize thay vì quay
    /// lại màn chờ ghép trận (vốn sẽ tự động join queue lại ngay khi vào).
    /// </summary>
    public void NavigateTo(SceneId target, SceneId backTarget)
    {
        _history.Push(backTarget);
        _loadingInternally = true;
        SceneManager.LoadScene(target.ToString());
    }

    /// <summary>
    /// Quay lại scene trước đó trong lịch sử.
    /// Không làm gì nếu đang bị khoá (IsBackLocked) hoặc lịch sử rỗng (đang ở scene gốc).
    /// </summary>
    public void GoBack()
    {
        if (IsBackLocked)
        {
            Debug.Log("[NavigationManager] Back bị khoá — đang trong trạng thái không cho phép thoát.");
            OnBackBlocked?.Invoke();
            return;
        }

        if (_history.Count == 0)
        {
            Debug.Log("[NavigationManager] Không còn scene trước đó — đang ở scene gốc.");
            return;
        }

        var previous = _history.Pop();
        _loadingInternally = true;
        SceneManager.LoadScene(previous.ToString());
    }

    public void LockBack()
    {
        if (IsBackLocked) return;
        IsBackLocked = true;
        OnBackLockChanged?.Invoke(true);
    }

    public void UnlockBack()
    {
        if (!IsBackLocked) return;
        IsBackLocked = false;
        OnBackLockChanged?.Invoke(false);
    }
}