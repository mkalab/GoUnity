/// <summary>
/// Mapping 2 chiều giữa board size (9/13/19) và SceneId tương ứng.
/// Dùng chung cho mọi nơi cần chuyển đổi — thêm board size mới chỉ sửa ở đây.
/// </summary>
public static class SceneHelper
{
    public static SceneId GetSceneIdFromBoardSize(int boardSize) => boardSize switch
    {
        9  => SceneId.Size9,
        13 => SceneId.Size13,
        19 => SceneId.Size19,
        _  => SceneId.Size9   // fallback an toàn
    };

    public static int GetBoardSizeFromSceneId(SceneId sceneId) => sceneId switch
    {
        SceneId.Size9  => 9,
        SceneId.Size13 => 13,
        SceneId.Size19 => 19,
        _              => 9
    };
}