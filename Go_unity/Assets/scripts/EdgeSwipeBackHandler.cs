using UnityEngine;

/// <summary>
/// Bắt sự kiện "quay lại": nút back hệ thống Android (3-button nav / gesture nav đều map vào
/// KeyCode.Escape trong Unity) + vuốt từ cạnh trái màn hình (giống swipe-back của iOS — cần thiết
/// vì iOS không gửi sự kiện back nào cho app như Android).
///
/// Gắn cùng GameObject với NavigationManager (Bootstrap), DontDestroyOnLoad.
/// Mọi điều kiện khoá (đang trong trận, v.v.) đều được NavigationManager.GoBack() tự xử lý —
/// script này chỉ có nhiệm vụ phát hiện input và gọi GoBack(), không tự kiểm tra lock.
/// </summary>
public class EdgeSwipeBackHandler : MonoBehaviour
{
    [Header("Edge Swipe Settings")]
    [Tooltip("Bề rộng vùng cạnh trái được tính là điểm bắt đầu vuốt hợp lệ (px màn hình thực)")]
    [SerializeField] private float edgeWidth = 60f;

    [Tooltip("Khoảng cách ngang tối thiểu để tính là 1 cú vuốt back (px)")]
    [SerializeField] private float minSwipeDistance = 120f;

    [Tooltip("Độ dịch ngang phải lớn hơn độ dịch dọc ít nhất bao nhiêu lần — để loại trừ vuốt dọc (cuộn list)")]
    [SerializeField] private float horizontalDominanceRatio = 1.5f;

    private bool    _tracking;
    private Vector2 _startPos;

    void Update()
    {
        HandleSystemBackKey();
        HandleEdgeSwipe();
    }

    // ── Android system back (3-button nav / Esc trên Editor, PC) ─────────────
    private void HandleSystemBackKey()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
            NavigationManager.Instance?.GoBack();
    }

    // ── Vuốt từ cạnh trái màn hình ─────────────────────────────────────────────
    private void HandleEdgeSwipe()
    {
        if (Input.touchCount > 0)
        {
            var touch = Input.GetTouch(0);
            bool began = touch.phase == TouchPhase.Began;
            bool ended = touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled;
            ProcessPointer(touch.position, began, ended);
        }
        else
        {
            // Fallback chuột — tiện test trong Editor / build PC, không ảnh hưởng build mobile.
            if (Input.GetMouseButtonDown(0))      ProcessPointer(Input.mousePosition, true, false);
            else if (Input.GetMouseButtonUp(0))   ProcessPointer(Input.mousePosition, false, true);
        }
    }

    private void ProcessPointer(Vector2 pos, bool began, bool ended)
    {
        if (began)
        {
            _tracking = pos.x <= edgeWidth; // chỉ track nếu điểm chạm bắt đầu trong vùng cạnh
            _startPos = pos;
            return;
        }

        if (ended && _tracking)
        {
            _tracking = false;
            Vector2 delta = pos - _startPos;

            bool movedRight   = delta.x >= minSwipeDistance;
            bool isHorizontal = Mathf.Abs(delta.x) >= Mathf.Abs(delta.y) * horizontalDominanceRatio;

            if (movedRight && isHorizontal)
                NavigationManager.Instance?.GoBack();
        }
    }
}