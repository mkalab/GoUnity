using System.Collections.Generic;
using UnityEngine;

public class AvatarPagination : MonoBehaviour
{
    [SerializeField] private List<GameObject> avatarButtons;

    [SerializeField] private int itemsPerPage = 12;

    private int currentPage = 0;

    private void Start()
    {
        ShowPage(0);
    }

    public void ShowPage(int page)
    {
        currentPage = page;

        for (int i = 0; i < avatarButtons.Count; i++)
        {
            bool shouldShow =
                i >= page * itemsPerPage &&
                i < (page + 1) * itemsPerPage;

            avatarButtons[i].SetActive(shouldShow);
        }
    }

    public void NextPage()
    {
        int maxPage =
            Mathf.CeilToInt((float)avatarButtons.Count / itemsPerPage) - 1;

        if (currentPage < maxPage)
        {
            ShowPage(currentPage + 1);
        }
    }

    public void PreviousPage()
    {
        if (currentPage > 0)
        {
            ShowPage(currentPage - 1);
        }
    }
}