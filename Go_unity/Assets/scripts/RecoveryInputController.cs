using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Panel nhập Recovery Code để khôi phục tài khoản trên thiết bị mới.
/// Gắn trong scene MainMenu, panel mặc định ẩn — mở bằng nút "Khôi phục tài khoản".
/// </summary>
public class RecoveryInputController : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject panelRoot;

    [Header("Inputs")]
    [SerializeField] private TMP_InputField codeInputField;
    [SerializeField] private Button         submitButton;
    [SerializeField] private Button         closeButton;
    [SerializeField] private TMP_Text       errorText;

    [Header("Success")]
    [SerializeField] private GameObject successPanel;
    [SerializeField] private TMP_Text   successText;
    [SerializeField] private Button     successCloseButton;

    void Start()
    {
        submitButton?.onClick.AddListener(OnSubmit);
        closeButton?.onClick.AddListener(ClosePanel);
        successCloseButton?.onClick.AddListener(() =>
        {
            HidePanel(successPanel);
            ClosePanel();
        });

        HidePanel(panelRoot);
        HidePanel(successPanel);
        HideError();
    }

    /// <summary>Gọi từ nút "Khôi phục tài khoản" trên MainMenu.</summary>
    public void OpenPanel()
    {
        if (codeInputField != null) codeInputField.text = "";
        HideError();
        ShowPanel(panelRoot);
    }

    public void ClosePanel() => HidePanel(panelRoot);

    private void OnSubmit()
    {
        string code = codeInputField != null ? codeInputField.text.Trim() : "";
        if (string.IsNullOrEmpty(code))
        {
            ShowError("Vui lòng nhập mã khôi phục");
            return;
        }

        submitButton.interactable = false;
        HideError();

        StartCoroutine(AccountManager.Instance.RecoverAccount(
            code,
            onSuccess: profile =>
            {
                submitButton.interactable = true;
                if (successText != null)
                    successText.text = $"Đã khôi phục tài khoản: {profile.username}";
                ShowPanel(successPanel);

                // Tài khoản đã đổi — cần reconnect WebSocket với userId mới
                NetworkManager.Instance.Connect();
            },
            onFail: error =>
            {
                submitButton.interactable = true;
                ShowError(error);
            }));
    }

    private void ShowError(string msg)
    {
        if (errorText == null) return;
        errorText.text = msg;
        errorText.gameObject.SetActive(true);
    }

    private void HideError()
    {
        if (errorText != null) errorText.gameObject.SetActive(false);
    }

    private static void ShowPanel(GameObject panel) { if (panel != null) panel.SetActive(true); }
    private static void HidePanel(GameObject panel) { if (panel != null) panel.SetActive(false); }
}