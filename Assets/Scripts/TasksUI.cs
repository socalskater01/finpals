using UnityEngine;
using UnityEngine.UI;

// The TANK TASKS screen in the tank's menu (roster -> TASKS): today's three tasks, your streak
// and when the next set arrives. BACK returns to the roster.
public class TasksUI : MonoBehaviour
{
    public bool IsOpen { get; private set; }
    public System.Action OnClosed;
    public bool Embedded { get; set; }
    GameObject root;

    public void Open()
    {
        gameObject.SetActive(true);
        if (root == null) Build();
        root.SetActive(true);
        IsOpen = true;
    }

    public void Close()
    {
        IsOpen = false;
        if (root != null) root.SetActive(false);
        OnClosed?.Invoke();
    }

    public void HidePage() { IsOpen = false; gameObject.SetActive(false); }

    void Build()
    {
        if (Embedded)
        {
            root = TasksPanel.CreateEmbedded(transform).gameObject;
            return;
        }
        root = new GameObject("Tasks", typeof(RectTransform));
        root.transform.SetParent(transform, false);
        var rt = (RectTransform)root.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        root.AddComponent<Image>().color = FinpalsUITheme.Current.Scrim;        // blocks taps to the tank
        MenuAquariumLight.Create(root.transform);
        var panel = TasksPanel.Create(root.transform, false);
        var prt = (RectTransform)panel.transform;
        prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f);
        prt.anchoredPosition = Vector2.zero;
        panel.OnBack = Close;
    }
}
