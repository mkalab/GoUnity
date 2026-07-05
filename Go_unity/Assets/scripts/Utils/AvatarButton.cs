using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Gắn lên mỗi nút avatar.
/// - SelectingAvatar scene: avatarData cố định (set trong Inspector).
/// - MyPage scene: avatarData null → tự đọc CurrentAvatarData từ AccountManager;
///   UIControllerMyPageScene gọi SetAvatarData() để cập nhật khi avatar thay đổi.
/// </summary>
public class AvatarButton : MonoBehaviour
{
    public static event Action<AvatarData> OnAvatarSelected;

    [SerializeField] private Button     button;
    [SerializeField] private Image     avatarImage;  
    [SerializeField] private AvatarData avatarData;   // null = dùng CurrentAvatarData

    private void Awake()
    {
        if (button == null) button = GetComponent<Button>();
        button.onClick.AddListener(OnClickAvatar);

        // Hiển thị sprite ban đầu
        RefreshImage();
    }

    /// <summary>
    /// Cập nhật avatarData + image động — dùng bởi UIControllerMyPageScene
    /// khi avatar của người chơi thay đổi.
    /// </summary>
    public void SetAvatarData(AvatarData data)
    {
        avatarData = data;
        RefreshImage();
    }

    private void RefreshImage()
    {
        var data = avatarData ?? AccountManager.Instance?.CurrentAvatarData;
        if (avatarImage != null && data != null)
        {
            avatarImage.sprite = data.smallAvatarSprite; // Gán vào thuộc tính .sprite
        }
    }

    private void OnClickAvatar()
    {
        var data = avatarData ?? AccountManager.Instance?.CurrentAvatarData;
        if (data != null)
            OnAvatarSelected?.Invoke(data);
    }
}