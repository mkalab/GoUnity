public static class GameSession
{
    public static SceneId        SelectedSize;
    public static MatchFoundData CurrentMatch;
    public static ReconnectData  PendingReconnect;

    /// <summary>
    /// Scene cần điều hướng tới SAU KHI account được thiết lập xong.
    /// MainMenuController set trước khi NavigateTo(Account).
    /// AccountSceneController đọc sau khi login/create thành công.
    /// </summary>
    public static SceneId AccountReturnScene;
}