using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Scene Account — được kích hoạt từ MainMenu khi người dùng chưa có tài khoản.
/// Hai chế độ:
///   - "Already have an account" (TogglePasscode): nhập passcode → Login
///   - "Create new account"       (ToggleName)   : nhập tên → Create
///
/// Sau khi thành công → điều hướng tới GameSession.AccountReturnScene.
///
/// Mapping Inspector với hierarchy trong hình:
///   alreadyHaveToggle  → TogglePasscode
///   createNewToggle    → ToggleName
///   enterPasscodePanel → EnterPasscodePanel
///   passcodeInput      → EnterPasscodePanel/InputField (TMP)
///   loginButton        → EnterPasscodePanel/LoginButton
///   loginFailedText    → EnterPasscodePanel/LoginFaild
///   enterNamePanel     → EnterNamePanel
///   nameInput          → EnterNamePanel/InputField (TMP)
///   createButton       → EnterNamePanel/CreateButton
///   nameErrorText      → EnterNamePanel/NotificationText
///
/// Sau khi tạo tài khoản: hiện newPasscodePanel để người dùng ghi lại passcode.
/// (Thêm panel này vào hierarchy nếu chưa có)
/// </summary>
public class AccountSceneController : MonoBehaviour
{
    [Header("Mode Toggles")]
    [SerializeField] private Toggle alreadyHaveToggle;  // TogglePasscode
    [SerializeField] private Toggle createNewToggle;    // ToggleName

    [Header("Passcode Panel (Already have an account)")]
    [SerializeField] private GameObject    enterPasscodePanel;
    [SerializeField] private TMP_InputField passcodeInput;
    [SerializeField] private Button         loginButton;
    [SerializeField] private TMP_Text       loginFailedText;  // LoginFaild object

    [Header("Name Panel (Create new account)")]
    [SerializeField] private GameObject    enterNamePanel;
    [SerializeField] private TMP_InputField nameInput;
    [SerializeField] private Button         createButton;
    [SerializeField] private TMP_Text       nameErrorText;    // NotificationText

    void Start()
    {
        alreadyHaveToggle.onValueChanged.AddListener(isOn => { if (isOn) ShowPasscodeMode(); });
        createNewToggle.onValueChanged.AddListener(isOn   => { if (isOn) ShowCreateMode(); });

        loginButton.onClick.AddListener(OnLoginClick);
        createButton.onClick.AddListener(OnCreateClick);

        HideError();

        // Mặc định chọn "Create new account"
        createNewToggle.isOn = true;
        ShowCreateMode();
    }

    private void ShowPasscodeMode()
    {
        enterPasscodePanel.SetActive(true);
        enterNamePanel.SetActive(false);
        HideError();
    }

    private void ShowCreateMode()
    {
        enterPasscodePanel.SetActive(false);
        enterNamePanel.SetActive(true);
        HideError();
    }

    // ── Login bằng Passcode ───────────────────────────────────────────────────

    private void OnLoginClick()
    {
        string code = passcodeInput.text.Trim();
        if (string.IsNullOrEmpty(code))
        {
            ShowError(loginFailedText, "Vui lòng nhập passcode");
            return;
        }

        loginButton.interactable = false;
        HideError();

        StartCoroutine(AccountManager.Instance.RecoverAccount(code,
            onSuccess: _ =>
            {
                loginButton.interactable = true;
                NetworkManager.Instance.Connect();
                ProceedToReturnScene();
            },
            onFail: error =>
            {
                loginButton.interactable = true;
                ShowError(loginFailedText, error);
            }));
    }

    // ── Tạo tài khoản mới ────────────────────────────────────────────────────

    private void OnCreateClick()
    {
        string username = nameInput.text.Trim();

        // Validate phía client trước để phản hồi nhanh, không chờ server
        if (!IsValidUsername(username))
        {
            ShowError(nameErrorText, "Tên cần 3–15 ký tự, chỉ chứa chữ và số");
            return;
        }

        createButton.interactable = false;
        HideError();

        StartCoroutine(AccountManager.Instance.CreateNewAccount(username,
            onSuccess: (_, passcode) =>
            {
                createButton.interactable = true;
                NetworkManager.Instance.Connect();
                enterNamePanel.SetActive(false);
                ProceedToReturnScene();
            },
            onFail: error =>
            {
                createButton.interactable = true;
                // Server trả về message cụ thể: "Tên đã tồn tại", "Tên không hợp lệ"...
                ShowError(nameErrorText, error);
            }));
    }

    // ── Navigation ────────────────────────────────────────────────────────────

    private void ProceedToReturnScene()
    {
        // Quay lại đúng màn mà người dùng định vào trước khi bị chặn
        var returnScene = GameSession.AccountReturnScene;

        // ChooseSize là default hợp lý — người dùng muốn chơi
        if (returnScene == SceneId.MainMenu || returnScene == SceneId.Account)
            returnScene = SceneId.ChooseSize;

        // backTarget = MainMenu: sau khi vào ChooseSize/MyPage, back sẽ về MainMenu
        NavigationManager.Instance.NavigateTo(returnScene, SceneId.MainMenu);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static bool IsValidUsername(string name) =>
        !string.IsNullOrEmpty(name) &&
        name.Length >= 3 && name.Length <= 15 &&
        System.Text.RegularExpressions.Regex.IsMatch(name, @"^[a-zA-Z0-9]+$");

    private static void ShowError(TMP_Text target, string msg)
    {
        if (target == null) return;
        target.text = msg;
        target.gameObject.SetActive(true);
    }

    private void HideError()
    {
        if (loginFailedText != null) loginFailedText.gameObject.SetActive(false);
        if (nameErrorText   != null) nameErrorText.gameObject.SetActive(false);
    }
}