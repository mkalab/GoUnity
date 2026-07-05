using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// SelectingAvatar scene:
///   - Hiển thị image avatar đang dùng hiện tại (currentAvatarImage).
///   - Khi bấm bất kỳ AvatarButton → mở ConfirmPanel với thông tin avatar đó.
///   - Nút "Dùng avatar này" → gọi AccountManager.SetCurrentAvatar → bắn OnAvatarChanged
///     → UIControllerMyPageScene tự cập nhật khi quay về.
/// </summary>
public class UIControllerSelectingAvatarScene : MonoBehaviour
{
    [Header("Current Avatar (góc màn hình)")]
    [SerializeField] private Image currentAvatarImage;

    [Header("Confirm Panel")]
    [SerializeField] private GameObject confirmAvatarPanel;
    [SerializeField] private Image      avatarPreviewImage;    // large sprite
    [SerializeField] private TMP_Text   avatarNameText;
    [SerializeField] private TMP_Text   avatarConditionText;

    // Avatar được chọn tạm thời (chưa confirm)
    private AvatarData _pendingAvatarData;

    // ── Lifecycle ─────────────────────────────────────────────────────────────

    private void Awake()
    {
        confirmAvatarPanel.SetActive(false);

        // Hiển thị avatar đang dùng hiện tại
        var current = AccountManager.Instance.CurrentAvatarData;
        if (current != null && currentAvatarImage != null)
            currentAvatarImage.sprite = current.smallAvatarSprite;
    }

    private void OnEnable()
    {
        AvatarButton.OnAvatarSelected += ShowConfirmPanel;
    }

    private void OnDisable()
    {
        AvatarButton.OnAvatarSelected -= ShowConfirmPanel;
    }

    // ── Confirm Panel ─────────────────────────────────────────────────────────

    public void ShowConfirmPanel(AvatarData data)
    {
        if (data == null) return;

        _pendingAvatarData = data;

        confirmAvatarPanel.SetActive(true);
        avatarPreviewImage.sprite = data.largeAvatarSprite;
        avatarNameText.text       = data.nameCharText;
        avatarConditionText.text  = data.conditionText;
    }

    public void CloseConfirmPanel()
    {
        confirmAvatarPanel.SetActive(false);
        _pendingAvatarData = null;
    }

    public void ConfirmUseAvatar()
    {
        if (_pendingAvatarData == null) return;

        // Cập nhật avatar đang hiển thị ngay trong scene này
        if (currentAvatarImage != null)
            currentAvatarImage.sprite = _pendingAvatarData.smallAvatarSprite;

        // Thông báo toàn hệ thống (AccountManager sẽ fire OnAvatarChanged)
        AccountManager.Instance.SetCurrentAvatar(_pendingAvatarData);

        confirmAvatarPanel.SetActive(false);
        _pendingAvatarData = null;
    }
}