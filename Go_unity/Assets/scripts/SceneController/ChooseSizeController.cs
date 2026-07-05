using UnityEngine;

public class ChooseSizeController : MonoBehaviour
{
    public void ChooseSize9()  => SelectAndGo(SceneId.Size9);
    public void ChooseSize13() => SelectAndGo(SceneId.Size13);
    public void ChooseSize19() => SelectAndGo(SceneId.Size19);

    private void SelectAndGo(SceneId size)
    {
        GameSession.SelectedSize = size;
        NavigationManager.Instance.NavigateTo(SceneId.MatchMaking);
    }
}