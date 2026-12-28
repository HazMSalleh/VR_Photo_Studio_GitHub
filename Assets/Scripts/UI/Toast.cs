using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Short message that fades out at the bottom of the viewfinder ("Undo", "Lights reset"...).
public class Toast : MonoBehaviour
{
    static Toast instance;
    TextMeshProUGUI label;
    CanvasGroup group;
    float hideAt;

    public static void Show(string message, float seconds = 1.6f)
    {
        if (instance == null) instance = Build();
        if (instance == null) return;
        instance.label.text = message;
        instance.hideAt = Time.unscaledTime + seconds;
        instance.group.alpha = 1f;
        instance.transform.SetAsLastSibling();
        instance.gameObject.SetActive(true);
    }

    static Toast Build()
    {
        var area = GameObject.Find("ViewportArea");
        Transform parent = area != null ? area.transform : null;
        if (parent == null)
        {
            var canvas = FindAnyObjectByType<Canvas>();
            if (canvas == null) return null;
            parent = canvas.rootCanvas.transform;
        }
        var bg = UIKit.Box("Toast", parent, new Color(0.08f, 0.09f, 0.1f, 0.9f));
        bg.raycastTarget = false;
        UIKit.Place(bg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 24), new Vector2(300, 44));
        var t = bg.gameObject.AddComponent<Toast>();
        t.group = bg.gameObject.AddComponent<CanvasGroup>();
        t.group.blocksRaycasts = false;
        t.label = UIKit.Label(bg.transform, "", 18, UITheme.Text, TextAlignmentOptions.Center);
        UIKit.Stretch(t.label.rectTransform, new Vector2(12, 0), new Vector2(-12, 0));
        var fit = bg.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        return t;
    }

    void Update()
    {
        float left = hideAt - Time.unscaledTime;
        group.alpha = Mathf.Clamp01(left / 0.3f);
        if (left <= 0f) gameObject.SetActive(false);
    }

    void OnDestroy() { if (instance == this) instance = null; }
}
