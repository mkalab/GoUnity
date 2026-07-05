using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// MyPage scene — hiển thị username, ELO, avatar hiện tại.
/// Sau này bổ sung thêm: win/loss, lịch sử ván đấu, v.v.
/// </summary>
public class UIControllerMyPageScene : MonoBehaviour
{
    [Header("Profile Info")]
    [SerializeField] private TMP_Text usernameText;
    [SerializeField] private TMP_Text ratingText;

    [Header("Current Avatar Button")]
    [SerializeField] private AvatarButton currentAvatarButton;

    [Header("Avatar Preview Panel")]
    [SerializeField] private GameObject avatarPreviewPanel;
    [SerializeField] private Image      avatarPreviewImage;
    [SerializeField] private TMP_Text   avatarNameText;
    [SerializeField] private TMP_Text   avatarConditionText;

    // ── Lifecycle ─────────────────────────────────────────────────────────────

    private void OnEnable()
    {
        if (AccountManager.Instance != null)
        {
            AccountManager.Instance.OnAvatarChanged += OnAvatarChanged;
            AccountManager.Instance.OnAccountReady += OnProfileReady;
        }

        AvatarButton.OnAvatarSelected += ShowPreviewPanel;

        RefreshProfile();
        SyncCurrentAvatar();
    }

    private void OnDisable()
    {
        if (AccountManager.Instance != null)
        {
            AccountManager.Instance.OnAccountReady -= OnProfileReady;
            AccountManager.Instance.OnAvatarChanged -= OnAvatarChanged;
        }

        AvatarButton.OnAvatarSelected -= ShowPreviewPanel;
    }

    // ── Profile ───────────────────────────────────────────────────────────────

    private void OnProfileReady(PlayerProfile _) => RefreshProfile();

    private void RefreshProfile()
    {
        var profile = AccountManager.Instance?.Profile;
        if (profile == null) return;

        // Khi profile null (chưa load hoặc server chưa trả về):
        // Luôn ghi đè "---" thay vì để nguyên giá trị mặc định Inspector
        if (usernameText != null)
            usernameText.text = profile != null ? profile.username : "---";

        if (ratingText != null)
            ratingText.text = profile != null ? FormatRating(profile.rating) : "---";
    }

    /// <summary>
    /// Format rating: dưới 1000 hiển thị số nguyên, từ 1000 trở lên hiển thị dạng "1.2K".
    /// Ví dụ: 750 → "750" | 1500 → "1.5K" | 23000 → "23K"
    /// </summary>
    private static string FormatRating(int rating)
    {
        if (rating < 1000) return rating.ToString();
        float k = rating / 1000f;
        return k == Mathf.Floor(k) ? $"{(int)k}K" : $"{k:0.#}K";
    }

    // ── Avatar ────────────────────────────────────────────────────────────────

    private void SyncCurrentAvatar()
    {
        var data = AccountManager.Instance?.CurrentAvatarData;
        if (data == null) return;
        currentAvatarButton?.SetAvatarData(data);
    }

    private void OnAvatarChanged(AvatarData data)
    {
        currentAvatarButton?.SetAvatarData(data);
    }

    // ── Preview Panel ─────────────────────────────────────────────────────────

    public void ShowPreviewPanel(AvatarData data)
    {
        if (data == null) return;

        avatarPreviewPanel.SetActive(true);

        if (avatarPreviewImage != null) avatarPreviewImage.sprite = data.largeAvatarSprite;
        if (avatarNameText     != null) avatarNameText.text       = data.nameCharText;
        if (avatarConditionText != null) avatarConditionText.text = data.conditionText;
    }

    public void CloseAvatarPreviewPanel()
    {
        if (avatarPreviewPanel != null)
            avatarPreviewPanel.SetActive(false);
    }

    // ── Navigation ────────────────────────────────────────────────────────────

    public void NavigateToSelectingAvatarScene()
    {
        NavigationManager.Instance.NavigateTo(SceneId.SelectingAvatar);
    }
}