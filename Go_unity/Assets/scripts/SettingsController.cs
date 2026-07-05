using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Settings scene — hiện tại chỉ hiển thị passcode.
/// Các mục màu bàn cờ / âm nhạc / quân cờ sẽ thêm sau.
/// </summary>
public class SettingsController : MonoBehaviour
{
    [Header("Passcode")]
    [SerializeField] private TMP_Text   passcodeText;
    [SerializeField] private Button     copyPasscodeButton;
    // [SerializeField] private GameObject passcodeMissingWarning; // hiện khi cache local đã mất

    void Start()
    {
        RefreshPasscodeDisplay();

        copyPasscodeButton?.onClick.AddListener(() =>
        {
            GUIUtility.systemCopyBuffer = AccountManager.Instance.CachedPasscode;
        });
    }

    private void RefreshPasscodeDisplay()
    {
        string cached  = AccountManager.Instance.CachedPasscode;
        bool hasCached = !string.IsNullOrEmpty(cached);

        if (passcodeText != null)
            passcodeText.text = hasCached ? cached : "—";

        // if (passcodeMissingWarning != null)
        //     passcodeMissingWarning.SetActive(!hasCached);

        if (copyPasscodeButton != null)
            copyPasscodeButton.interactable = hasCached;
    }
}