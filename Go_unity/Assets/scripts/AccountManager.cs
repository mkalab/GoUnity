using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public class AccountManager : MonoBehaviour
{
    public static AccountManager Instance { get; private set; }

    private string baseUrl => ServerConfig.Instance.HttpBaseUrl;

    public string        UserId         { get; private set; }
    public bool          IsReady        { get; private set; }
    public bool          IsInitializing { get; private set; }
    public PlayerProfile Profile        { get; private set; }

    /// <summary>Passcode plaintext từ SaveData — nguồn duy nhất để hiển thị ở Settings.</summary>
    public string CachedPasscode => SaveManager.Instance.Data.passcode;

    /// <summary>True nếu máy đang giữ UserId — phân biệt "chưa có account" vs "server tạm down".</summary>
    public bool HasLocalAccount => !string.IsNullOrEmpty(UserId);

    public event Action<PlayerProfile> OnAccountReady;
    public event Action<string>        OnError;

    [Header("Avatar")]
    [SerializeField] private AvatarData defaultAvatarData;

    // ── Lifecycle ─────────────────────────────────────────────────────────────

    void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        InitDefaultAvatar();
    }

    void Start()
    {
        // Đọc từ SaveData thay vì PlayerPrefs trực tiếp
        UserId = SaveManager.Instance.Data.userId;

        if (!string.IsNullOrEmpty(UserId))
        {
            // Restore avatar từ cache local ngay lập tức (trước khi server trả về)
            // để UI hiển thị đúng avatar ngay, không phải đợi network
            RestoreAvatarFromLocalCache();

            IsInitializing = true;
            StartCoroutine(FetchProfile(UserId));
        }
    }

    // ── Auto-login ────────────────────────────────────────────────────────────

    private IEnumerator FetchProfile(string userId)
    {
        var req = UnityWebRequest.Get($"{baseUrl}/api/account/{userId}");
        yield return req.SendWebRequest();

        IsInitializing = false;

        if (req.result == UnityWebRequest.Result.Success)
        {
            Profile = JsonUtility.FromJson<PlayerProfile>(req.downloadHandler.text);

            // Server là nguồn chân lý — sync avatarId về SaveData nếu khác
            if (SaveManager.Instance.Data.avatarId != Profile.avatarId)
            {
                SaveManager.Instance.Data.avatarId = Profile.avatarId;
                SaveManager.Instance.Save();
            }

            RestoreAvatarFromProfile();
            IsReady = true;
            OnAccountReady?.Invoke(Profile);
            yield break;
        }

        if (req.responseCode == 404)
        {
            // Server xác nhận account không tồn tại → xóa hẳn
            SaveManager.Instance.Data.userId   = "";
            SaveManager.Instance.Data.passcode = "";
            SaveManager.Instance.Save();
            UserId = "";
            OnError?.Invoke("Tài khoản đã lưu không còn hợp lệ — vui lòng tạo mới hoặc nhập passcode.");
        }
        else
        {
            // Lỗi mạng/server tạm down — GIỮ NGUYÊN UserId, không xóa
            OnError?.Invoke($"Không kết nối được server ({req.responseCode}): {req.error}");
        }
    }

    // ── Tạo tài khoản mới ────────────────────────────────────────────────────

    public IEnumerator CreateNewAccount(string username,
                                        Action<PlayerProfile, string> onSuccess,
                                        Action<string> onFail)
    {
        var body = JsonUtility.ToJson(new CreateAccountRequest { username = username });
        var req  = new UnityWebRequest($"{baseUrl}/api/account/create", "POST")
        {
            uploadHandler   = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)),
            downloadHandler = new DownloadHandlerBuffer()
        };
        req.SetRequestHeader("Content-Type", "application/json");

        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            onFail?.Invoke(req.downloadHandler.text);
            yield break;
        }

        var result = JsonUtility.FromJson<CreateAccountResult>(req.downloadHandler.text);

        UserId = result.id;

        // Ghi tất cả vào SaveData rồi Save 1 lần duy nhất
        SaveManager.Instance.Data.userId   = result.id;
        SaveManager.Instance.Data.passcode = result.passcode;
        SaveManager.Instance.Data.avatarId = 1;
        SaveManager.Instance.Save();

        Profile = new PlayerProfile
        {
            id       = result.id,
            username = result.username,
            rating   = result.rating,
            avatarId = 1
        };

        RestoreAvatarFromProfile();

        IsReady = true;
        onSuccess?.Invoke(Profile, result.passcode);
        OnAccountReady?.Invoke(Profile);
    }

    // ── Đăng nhập bằng Passcode ───────────────────────────────────────────────

    public IEnumerator RecoverAccount(string passcode,
                                      Action<PlayerProfile> onSuccess,
                                      Action<string> onFail)
    {
        var json = JsonUtility.ToJson(new RecoverRequest { recoveryCode = passcode });
        var req  = new UnityWebRequest($"{baseUrl}/api/account/recover", "POST")
        {
            uploadHandler   = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)),
            downloadHandler = new DownloadHandlerBuffer()
        };
        req.SetRequestHeader("Content-Type", "application/json");

        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            onFail?.Invoke("Passcode không đúng hoặc đã hết hiệu lực");
            yield break;
        }

        Profile = JsonUtility.FromJson<PlayerProfile>(req.downloadHandler.text);
        UserId  = Profile.id;

        SaveManager.Instance.Data.userId   = Profile.id;
        SaveManager.Instance.Data.passcode = passcode;
        SaveManager.Instance.Data.avatarId = Profile.avatarId;
        SaveManager.Instance.Save();

        RestoreAvatarFromProfile();

        IsReady = true;
        onSuccess?.Invoke(Profile);
        OnAccountReady?.Invoke(Profile);
    }

    // ── Tạo lại Passcode ──────────────────────────────────────────────────────

    public IEnumerator GenerateRecoveryCode(Action<string> onSuccess, Action<string> onFail)
    {
        var req = UnityWebRequest.PostWwwForm($"{baseUrl}/api/account/{UserId}/recovery-code", "");
        req.downloadHandler = new DownloadHandlerBuffer();

        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            onFail?.Invoke(req.error);
            yield break;
        }

        var resp = JsonUtility.FromJson<RecoveryCodeResponse>(req.downloadHandler.text);

        SaveManager.Instance.Data.passcode = resp.recoveryCode;
        SaveManager.Instance.Save();

        onSuccess?.Invoke(resp.recoveryCode);
    }

    // ── Avatar ────────────────────────────────────────────────────────────────

    public AvatarData CurrentAvatarData { get; private set; }
    public Sprite     CurrentAvatarSprite => CurrentAvatarData?.smallAvatarSprite;
    public event Action<AvatarData> OnAvatarChanged;

    public void SetCurrentAvatar(AvatarData avatarData)
    {
        if (avatarData == null) return;

        CurrentAvatarData = avatarData;
        OnAvatarChanged?.Invoke(avatarData);

        if (Profile != null)
            Profile.avatarId = avatarData.avatarId;

        // Lưu local ngay lập tức để lần mở tiếp theo restore được
        SaveManager.Instance.Data.avatarId = avatarData.avatarId;
        SaveManager.Instance.Save();

        // Ghi lên server trong background
        StartCoroutine(PushAvatarToServer(avatarData.avatarId));
    }

    private IEnumerator PushAvatarToServer(int avatarId)
    {
        if (string.IsNullOrEmpty(UserId)) yield break;

        var body = JsonUtility.ToJson(new UpdateAvatarRequest { avatarId = avatarId });
        var req  = new UnityWebRequest($"{baseUrl}/api/account/{UserId}/avatar", "PUT")
        {
            uploadHandler   = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)),
            downloadHandler = new DownloadHandlerBuffer()
        };
        req.SetRequestHeader("Content-Type", "application/json");

        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
            Debug.LogWarning($"[AccountManager] Push avatar thất bại: {req.error}");
        else
            Debug.Log($"[AccountManager] Avatar {avatarId} đã lưu lên server.");
    }

    // ── Restore helpers ───────────────────────────────────────────────────────

    /// <summary>
    /// Restore từ SaveData.avatarId — dùng khi app vừa mở, trước khi server trả về.
    /// Cho phép UI hiển thị đúng avatar ngay lập tức mà không cần chờ network.
    /// </summary>
    private void RestoreAvatarFromLocalCache()
    {
        int cachedId = SaveManager.Instance.Data.avatarId;
        var data = AvatarRegistry.Instance != null
            ? AvatarRegistry.Instance.GetByIdOrFallback(cachedId)
            : defaultAvatarData;
        CurrentAvatarData = data;
    }

    /// <summary>
    /// Restore từ Profile.avatarId — sau khi FetchProfile trả về thành công.
    /// Server là nguồn chân lý; override local cache nếu khác.
    /// </summary>
    private void RestoreAvatarFromProfile()
    {
        if (Profile == null) return;
        var data = AvatarRegistry.Instance != null
            ? AvatarRegistry.Instance.GetByIdOrFallback(Profile.avatarId)
            : defaultAvatarData;
        CurrentAvatarData = data;
        // Không fire OnAvatarChanged — đây là restore tự động, không phải user action
    }

    private void InitDefaultAvatar()
    {
        if (CurrentAvatarData == null)
            CurrentAvatarData = defaultAvatarData;
    }
}

[Serializable] public class PlayerProfile        { public string id, username; public int rating; public int avatarId; }
[Serializable] public class RecoveryCodeResponse { public string recoveryCode; }
[Serializable] public class RecoverRequest       { public string recoveryCode; }
[Serializable] public class CreateAccountRequest { public string username; }
[Serializable] public class CreateAccountResult  { public string id, username, passcode; public int rating; }
[Serializable] public class UpdateAvatarRequest  { public int avatarId; }