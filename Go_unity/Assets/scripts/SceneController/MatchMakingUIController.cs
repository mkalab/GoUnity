using TMPro;
using UnityEngine;

public class MatchMakingUIController : MonoBehaviour
{
    [SerializeField] private TMP_Text statusText;

    void Start()
    {
        NetworkManager.Instance.OnMatchFound  += HandleMatchFound;
        NetworkManager.Instance.OnServerError += HandleError;

        if (statusText != null) statusText.text = "Match Making...";

        int boardSize = SceneHelper.GetBoardSizeFromSceneId(GameSession.SelectedSize);
        NetworkManager.Instance.JoinQueue(boardSize);
    }

    void OnDestroy()
    {
        if (NetworkManager.Instance == null) return;
        NetworkManager.Instance.OnMatchFound  -= HandleMatchFound;
        NetworkManager.Instance.OnServerError -= HandleError;
        NetworkManager.Instance.LeaveQueue();
    }

    private void HandleMatchFound(MatchFoundData match)
    {
        GameSession.CurrentMatch = match;
        NavigationManager.Instance.NavigateTo(
            SceneHelper.GetSceneIdFromBoardSize(match.boardSize), SceneId.ChooseSize);
    }

    private void HandleError(string message)
    {
        if (statusText != null) statusText.text = $"Error: {message}";
    }

    public void CancelMatchmaking()
    {
        NavigationManager.Instance.GoBack();
    }

    // ← Đã xoá SceneIdToBoardSize và BoardSizeToSceneId — dùng SceneHelper thay thế
}