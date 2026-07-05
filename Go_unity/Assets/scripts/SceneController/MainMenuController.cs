using UnityEngine;

public class MainMenuController : MonoBehaviour
{
    private SceneId _pendingScene;
    private bool _waitingForAccount;

    [Header("Audio")]
    [SerializeField] private SoundEventChannel musicChannel;
    [SerializeField] private SoundData         bgSound;

    void Start()
    {
        AccountManager.Instance.OnAccountReady += OnAccountReady;
        AccountManager.Instance.OnError += OnAccountError;
        NetworkManager.Instance.OnReconnectMatch += HandleReconnectMatch;

        // Nếu account đã ready từ trước (quay lại MainMenu sau khi login)
        if (AccountManager.Instance.IsReady && !NetworkManager.Instance.IsConnected)
            NetworkManager.Instance.Connect();


        musicChannel.RaiseEvent(bgSound);
    }

    void OnDestroy()
    {
        if (AccountManager.Instance != null)
        {
            AccountManager.Instance.OnAccountReady -= OnAccountReady;
            AccountManager.Instance.OnError -= OnAccountError;
        }
        if (NetworkManager.Instance != null)
            NetworkManager.Instance.OnReconnectMatch -= HandleReconnectMatch;
    }

    // ── Điều hướng từ nút MainMenu ────────────────────────────────────────────

    public void LoadChooseSizeScene() => TryNavigate(SceneId.ChooseSize);
    public void LoadMyPageScene() => TryNavigate(SceneId.MyPage);
    public void LoadWatchLiveScene() => TryNavigate(SceneId.WatchLive);
    public void LoadSettingsScene() => TryNavigate(SceneId.Settings);

    // ── Logic kiểm tra tài khoản ──────────────────────────────────────────────

    private void TryNavigate(SceneId target)
    {
        // Case 1: Đã login xong → đi thẳng
        if (AccountManager.Instance.IsReady)
        {
            NavigationManager.Instance.NavigateTo(target);
            return;
        }

        _pendingScene = target;

        // Case 2: Đang fetch profile (app vừa mở, chờ server trả về)
        if (AccountManager.Instance.IsInitializing)
        {
            _waitingForAccount = true;
            // TODO: hiện loading spinner
            Debug.Log("[MainMenu] Đang xác thực tài khoản, vui lòng chờ...");
            return;
        }

        // Case 3: Có UserId local nhưng server không reach được (server down, mất mạng...)
        // KHÔNG đẩy vào Account scene — tài khoản vẫn hợp lệ, chỉ là server tạm thời không liên lạc được.
        // Vẫn cho navigate bình thường — WS sẽ connect sau khi server khả dụng lại.
        if (AccountManager.Instance.HasLocalAccount)
        {
            Debug.LogWarning("[MainMenu] Server không khả dụng nhưng có tài khoản local — navigate optimistic.");
            // Vẫn thử kết nối WS — sẽ tự retry khi server khả dụng trở lại
            if (!NetworkManager.Instance.IsConnected)
                NetworkManager.Instance.Connect();
            NavigationManager.Instance.NavigateTo(target);
            return;
        }

        // Case 4: Chưa có tài khoản bao giờ (cài lần đầu)
        GameSession.AccountReturnScene = target;
        NavigationManager.Instance.NavigateTo(SceneId.Account);
    }

    private void OnAccountReady(PlayerProfile _)
    {
        if (!NetworkManager.Instance.IsConnected)
            NetworkManager.Instance.Connect();

        if (!_waitingForAccount) return;
        _waitingForAccount = false;
        NavigationManager.Instance.NavigateTo(_pendingScene);
    }

    private void OnAccountError(string error)
    {
        if (_waitingForAccount)
        {
            _waitingForAccount = false;

            if (AccountManager.Instance.HasLocalAccount)
            {
                // Có account local, server tạm thời không reach được → navigate optimistic
                Debug.LogWarning($"[MainMenu] Server lỗi: {error} — navigate optimistic với account local.");
                if (!NetworkManager.Instance.IsConnected)
                    NetworkManager.Instance.Connect();
                NavigationManager.Instance.NavigateTo(_pendingScene);
            }
            else
            {
                // Thực sự không có account (404) → Account scene
                Debug.Log($"[MainMenu] Không có account: {error} → Account scene");
                GameSession.AccountReturnScene = _pendingScene;
                NavigationManager.Instance.NavigateTo(SceneId.Account);
            }
        }
    }

    // ── Reconnect mid-game ────────────────────────────────────────────────────

    private void HandleReconnectMatch(ReconnectData data)
    {
        GameSession.CurrentMatch = new MatchFoundData
        {
            matchId = data.matchId,
            color = data.color,
            boardSize = data.boardSize,
            opponent = data.opponent,
            time = new TimeConfig
            {
                mainTimeSeconds = 0,
                incrementSeconds = data.incrementSeconds
            }
        };
        GameSession.PendingReconnect = data;

        var sceneId = SceneHelper.GetSceneIdFromBoardSize(data.boardSize);
        NavigationManager.Instance.NavigateTo(sceneId, SceneId.ChooseSize);
    }
}