using UnityEngine;

[CreateAssetMenu(fileName = "AvatarData", menuName = "Scriptable Objects/AvatarData")]
public class AvatarData : ScriptableObject
{
    public int    avatarId;           // khớp cột avatar_id trong DB (1–30)
    public Sprite largeAvatarSprite;  // hiển thị trong PreviewPanel / ConfirmPanel
    public Sprite smallAvatarSprite;  // hiển thị trên AvatarButton và MyPage
    public string nameCharText;       // tên nhân vật — VD: "Hikaru", "Sai"
    public string conditionText;      // điều kiện mở khoá — VD: "Thắng 10 ván"
}