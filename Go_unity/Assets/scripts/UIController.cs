using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Quản lý toàn bộ UI của ván cờ — tách biệt hoàn toàn khỏi GameManager.
///
/// Trách nhiệm:
///   - Bind button click → forward lên GameManager
///   - Hiển thị turn, capture count sau mỗi nước đi
///   - Hiển thị thông báo nước đi không hợp lệ (tự ẩn sau 2s)
///   - Hiển thị / ẩn Game Over panel
///   - Hiển thị thông tin người chơi (tên, rating, avatar)
///
/// KHÔNG chứa game logic — chỉ display và input forwarding.
/// </summary>
public class UIController : MonoBehaviour
{
    // ─── Inspector — Player Info ──────────────────────────────────────────────

    [System.Serializable]
    public class PlayerPanelRefs
    {
        public Image avatarImage;
        public TMP_Text nameText;
        public TMP_Text eloText;
        public TMP_Text captureText;
        public Image sideImage;    // icon đá đen/trắng
        public TMP_Text timerText;    // nằm trong TimerPanel
    }

    [Header("Player Panels (Player1 = Tôi, Player2 = Đối thủ)")]
    [SerializeField] private PlayerPanelRefs player1Panel; // luôn là "tôi" trong trận online
    [SerializeField] private PlayerPanelRefs player2Panel; // luôn là "đối thủ"

    [Header("Stone Icons")]
    [SerializeField] private Sprite blackStoneSprite;
    [SerializeField] private Sprite whiteStoneSprite;

    [Header("Game Over Panel")]
    [SerializeField] private TMP_Text invalidMoveText;    // hiện lý do nước đi sai, tự ẩn sau 2s
    [SerializeField] private GameObject gameOverPanel;      // panel kết quả cuối ván
    [SerializeField] private TMP_Text gopPlayer1Avatar;
    [SerializeField] private TMP_Text gopPlayer1Name;
    [SerializeField] private TMP_Text gopPlayer1Elo;
    [SerializeField] private TMP_Text gopPlayer1PlusElo;
    [SerializeField] private TMP_Text gopPlayer2Avatar;
    [SerializeField] private TMP_Text gopPlayer2Name;
    [SerializeField] private TMP_Text gopPlayer2Elo;
    [SerializeField] private TMP_Text gopPlayer2PlusElo;
    [SerializeField] private TMP_Text gameOverResultText; // "B+R", "W+6.5", ...

    [Header("Buttons")]
    [SerializeField] private Button passButton;
    [SerializeField] private Button undoButton;
    [SerializeField] private Button redoButton;
    [SerializeField] private Button resignButton;

    [Header("List Button")]
    [SerializeField] private Button listButton;
    [SerializeField] private GameObject listButtonPanel;
    [SerializeField] private Button closeListPanelButton;
    [SerializeField] private Button sendGameRecordButton;
    [SerializeField] private Button showResultButton;




    // ─── Private ──────────────────────────────────────────────────────────────

    private GameManager _gameManager;
    private Coroutine _hideInvalidMsgCoroutine;

    // ─── Init ─────────────────────────────────────────────────────────────────

    /// <summary>
    /// Gọi bởi GameManager.Start() — inject reference và bind tất cả buttons.
    /// </summary>
    public void Init(GameManager gameManager)
    {
        _gameManager = gameManager;

        passButton?.onClick.AddListener(_gameManager.HandlePass);
        resignButton?.onClick.AddListener(_gameManager.HandleResign);

        undoButton?.onClick.AddListener(_gameManager.HandleUndo);

        // newGameButton  ?.onClick.AddListener(_gameManager.InitNewGame);
        sendGameRecordButton?.onClick.AddListener(_gameManager.ExportSGF);
        closeListPanelButton?.onClick.AddListener(() =>
        {
            if (listButtonPanel.activeSelf)
            {
                listButtonPanel.SetActive(false);
                SetListButtonInteractable(true);
            }
            else
            {
                listButtonPanel.SetActive(true);
                SetListButtonInteractable(false);
            }
        });
        showResultButton?.onClick.AddListener(() => gameOverPanel.SetActive(!gameOverPanel.activeSelf));
        listButton?.onClick.AddListener(() => listButtonPanel.SetActive(!listButtonPanel.activeSelf));

        // HideInvalidMove();
        HideGameOver();
    }

    // ─── Gọi từ GameManager khi vào trận ──────────────────────────────
    public void SetPlayerPanels(PlayerData me, PlayerData opponent)
    {
        BindPanel(player1Panel, me);
        BindPanel(player2Panel, opponent);
    }

    private void BindPanel(PlayerPanelRefs panel, PlayerData data)
    {
        if (panel == null || data == null) return;
        if (panel.avatarImage != null) panel.avatarImage.sprite = data.avatar;
        if (panel.nameText != null) panel.nameText.text = data.name;
        if (panel.eloText != null) panel.eloText.text = data.rating.ToString();
        if (panel.sideImage != null) panel.sideImage.sprite = data.isBlack ? blackStoneSprite : whiteStoneSprite;
    }

    // ─── Player Info ──────────────────────────────────────────────────────────

    /// <summary>Hiển thị thông tin 2 người chơi — gọi 1 lần khi bắt đầu ván.</summary>
    // public void SetMatchData(MatchData match)
    // {
    //     if (match == null) return;
    //     SetPlayerUI(match.blackPlayer, player1Panel?.avatarImage, player1Panel?.nameText, player1Panel?.eloText);
    //     SetPlayerUI(match.whitePlayer, player2Panel?.avatarImage, player2Panel?.nameText, player2Panel?.eloText);
    // }

    // private void SetPlayerUI(PlayerData player, Image avatarImg, TMP_Text nameText, TMP_Text ratingText)
    // {
    //     if (player == null) return;
    //     if (avatarImg != null) avatarImg.sprite = player.avatar;
    //     if (nameText != null) nameText.text = player.name;
    //     if (ratingText != null) ratingText.text = player.rating.ToString();
    // }

    // ─── Turn & Captures ──────────────────────────────────────────────────────

    /// <summary>
    /// Cập nhật turn indicator và capture count sau mỗi nước đi / undo / pass.
    /// Gọi bởi GameManager với state hiện tại.
    /// </summary>
    public void RefreshGameStatus(bool isBlackTurn, int blackCaptures, int whiteCaptures, bool player1IsBlack)
    {
        int p1Captures = player1IsBlack ? blackCaptures : whiteCaptures;
        int p2Captures = player1IsBlack ? whiteCaptures : blackCaptures;

        if (player1Panel?.captureText != null) player1Panel.captureText.text = $"x {p1Captures}";
        if (player2Panel?.captureText != null) player2Panel.captureText.text = $"x {p2Captures}";
    }

    // ─── Invalid Move Feedback ────────────────────────────────────────────────

    /// <summary>Hiện thông báo nước đi không hợp lệ, tự ẩn sau 2 giây.</summary>
    // public void ShowInvalidMove(string reason)
    // {
    //     if (invalidMoveText == null) return;

    //     invalidMoveText.text = reason switch
    //     {
    //         "Occupied" => "Ô này đã có quân!",
    //         "Suicide" => "Nước đi tự sát!",
    //         "Ko" => "Vi phạm luật Ko!",
    //         "Out of bounds" => "Ngoài bàn cờ!",
    //         _ => reason
    //     };

    //     invalidMoveText.gameObject.SetActive(true);

    //     if (_hideInvalidMsgCoroutine != null)
    //         StopCoroutine(_hideInvalidMsgCoroutine);
    //     _hideInvalidMsgCoroutine = StartCoroutine(HideInvalidMoveAfterDelay(2f));
    // }

    // private void HideInvalidMove()
    // {
    //     if (invalidMoveText != null)
    //         invalidMoveText.gameObject.SetActive(false);
    // }

    // private IEnumerator HideInvalidMoveAfterDelay(float seconds)
    // {
    //     yield return new WaitForSeconds(seconds);
    //     HideInvalidMove();
    // }

    // ─── Timers ───────────────────────────────────────────────────────────────
    public void UpdateTimers(double blackMs, double whiteMs, bool player1IsBlack)
    {
        double p1Ms = player1IsBlack ? blackMs : whiteMs;
        double p2Ms = player1IsBlack ? whiteMs : blackMs;

        if (player1Panel?.timerText != null) player1Panel.timerText.text = FormatTime(p1Ms);
        if (player2Panel?.timerText != null) player2Panel.timerText.text = FormatTime(p2Ms);
    }

    private static string FormatTime(double ms)
    {
        int totalSec = Mathf.CeilToInt((float)(ms / 1000.0));
        totalSec = Mathf.Max(0, totalSec);
        return $"{totalSec / 60:00}:{totalSec % 60:00}";
    }

    // ─── Game Over ────────────────────────────────────────────────────────────

    /// <summary>Hiện panel kết quả khi ván kết thúc.</summary>
    public void ShowGameOver(string result)
    {
        if (gameOverPanel != null) gameOverPanel.SetActive(true);
        if (gameOverResultText != null) gameOverResultText.text = result;

        // Disable pass/undo sau khi game over
        if (passButton != null) passButton.interactable = false;
        if (undoButton != null) undoButton.interactable = false;
        if (resignButton != null) resignButton.interactable = false;
    }

    private void HideGameOver()
    {
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (passButton != null) passButton.interactable = true;
        if (undoButton != null) undoButton.interactable = true;
        if (resignButton != null) resignButton.interactable = true;
    }

    // ─── Disable/Enable Buttons ────────────────────────────────────────────────

    /// <summary>Enable/disable.</summary>
    public void SetUndoButtonInteractable(bool canUndo)
    {
        if (undoButton != null) undoButton.interactable = canUndo;
    }

    public void SetListButtonInteractable(bool canClick)
    {
        if (listButton != null) listButton.interactable = canClick;
    }

    // ─── Reset ────────────────────────────────────────────────────────────────

    /// <summary>Reset toàn bộ UI về trạng thái đầu ván — gọi khi New Game.</summary>
    public void ResetForNewGame(bool isBlackTurn, int blackCaptures, int whiteCaptures, bool player1IsBlack)
    {
        // HideInvalidMove();
        HideGameOver();
        RefreshGameStatus(isBlackTurn, blackCaptures, whiteCaptures, player1IsBlack);
        SetUndoButtonInteractable(false);
    }

    // public void SetNewGameInteractable(bool canStart)
    // {
    //     if (newGameButton != null) newGameButton.interactable = canStart;
    // }
}