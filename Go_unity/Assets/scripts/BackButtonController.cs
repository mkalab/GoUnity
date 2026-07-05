using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Gắn vào GameObject chứa nút Back trong UI của từng scene — KỂ CẢ scene chơi cờ
/// (Size9/13/19). Nút tự ẩn (không hiển thị, không bắt click) khi NavigationManager đang bị
/// khoá (vd. đang chơi 1 trận online thật qua matchmaking), và tự hiện lại khi được mở khoá
/// (vd. ván kết thúc) hoặc ở các chế độ không bị khoá (xem trực tiếp, xem lại ván đấu...).
///
/// Lưu ý: ẩn bằng CanvasGroup (alpha + blocksRaycasts) chứ KHÔNG dùng gameObject.SetActive(false)
/// trên chính object chứa script này — nếu dùng SetActive, OnDisable() sẽ hủy đăng ký sự kiện
/// và nút sẽ không bao giờ hiện lại được khi mở khoá. Nếu cần GameObject riêng (không chung với
/// script) thì gắn script lên 1 object cha luôn active, kéo Button con vào field bên dưới.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class BackButtonController : MonoBehaviour
{
    [SerializeField] private Button      backButton;
    private CanvasGroup _canvasGroup;

    void Awake()
    {
        if (backButton == null) backButton = GetComponent<Button>();
        _canvasGroup = GetComponent<CanvasGroup>();
    }

    void OnEnable()
    {
        if (backButton != null)
            backButton.onClick.AddListener(HandleClick);

        if (NavigationManager.Instance != null)
        {
            NavigationManager.Instance.OnBackLockChanged += HandleLockChanged;
            RefreshVisibility();
        }
    }

    void OnDisable()
    {
        if (backButton != null)
            backButton.onClick.RemoveListener(HandleClick);

        if (NavigationManager.Instance != null)
            NavigationManager.Instance.OnBackLockChanged -= HandleLockChanged;
    }

    private void HandleClick() => NavigationManager.Instance.GoBack();

    private void HandleLockChanged(bool _) => RefreshVisibility();

    private void RefreshVisibility()
    {
        bool visible = NavigationManager.Instance.CanGoBack;
        _canvasGroup.alpha          = visible ? 1f : 0f;
        _canvasGroup.blocksRaycasts = visible;
        _canvasGroup.interactable   = visible;
    }
}