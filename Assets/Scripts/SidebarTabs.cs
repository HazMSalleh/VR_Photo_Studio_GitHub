using UnityEngine;
using UnityEngine.UI;

// Simple tab bar: one button per page, only the chosen page is shown.
public class SidebarTabs : MonoBehaviour
{
    public Button[] tabs;
    public GameObject[] pages;
    public int startTab = 0;
    public Color normalColor = new Color(0.22f, 0.24f, 0.28f, 1f);
    public Color selectedColor = new Color(0.20f, 0.55f, 0.35f, 1f);

    public int Current { get; private set; } = -1;

    void Start()
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;
            tabs[i].onClick.AddListener(() => Show(index));
        }
        Show(startTab);
    }

    public void Show(int index)
    {
        Current = index;
        for (int i = 0; i < pages.Length; i++)
            if (pages[i] != null) pages[i].SetActive(i == index);
        for (int i = 0; i < tabs.Length; i++)
            if (tabs[i] != null && tabs[i].targetGraphic is Image img)
                img.color = i == index ? selectedColor : normalColor;
    }
}
