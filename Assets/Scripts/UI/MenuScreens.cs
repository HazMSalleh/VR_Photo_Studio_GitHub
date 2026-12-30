using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Home menu (Scene 1) and mode selection (Scene 2): bigger buttons and a glowing title.
// Done at start-up by Phase5Bootstrap, so the scenes themselves are not edited.
public static class MenuScreens
{
    public const string Title = "VR Photography Studio";

    public static void Apply(Canvas canvas)
    {
        // Laid out in the scene already: only the web version differs
        if (canvas.TryGetComponent(out SceneUI _))
        {
            if (WebSupport.IsWeb)
                foreach (var b in canvas.GetComponentsInChildren<Button>(true)) if (b.name == "Btn_Quit") b.gameObject.SetActive(false);
            return;
        }

        var root = canvas.transform;
        RectTransform Find(string n)
        {
            foreach (var t in root.GetComponentsInChildren<RectTransform>(true)) if (t.name == n) return t;
            return null;
        }

        var enter = Find("Btn_EnterStudio");
        if (enter != null)
        {
            // ---- Scene 1: title, then Enter Studio and Quit
            Place(enter, new Vector2(0, -40), new Vector2(440, 96), 38);
            var quit = Find("Btn_Quit");
            Place(quit, new Vector2(0, -160), new Vector2(440, 76), 30);
            if (WebSupport.IsWeb && quit != null) quit.gameObject.SetActive(false); // a page cannot close its own tab
            if (Find("Txt_Title") == null) GlowTitle(root);
        }

        var tutorial = Find("Btn_Tutorial");
        if (tutorial != null)
        {
            // ---- Scene 2: two big mode cards and Back
            Place(tutorial, new Vector2(-200, 20), new Vector2(360, 300), 40);
            Place(Find("Btn_Sandbox"), new Vector2(200, 20), new Vector2(360, 300), 40);
            Card(tutorial, "Learning Mode", "Step-by-step lessons in\nclassic portrait lighting");
            Card(Find("Btn_Sandbox"), "Free Sandbox", "Set up lights, model and\ncamera any way you like");
            Place(Find("Btn_Back"), new Vector2(0, -250), new Vector2(240, 70), 28);
        }
    }

    static void Card(RectTransform rt, string title, string line)
    {
        if (rt == null) return;
        var t = rt.GetComponentInChildren<TextMeshProUGUI>(true);
        if (t == null) return;
        t.characterSpacing = 0f;
        t.lineSpacing = 10f;
        t.text = $"<b>{title}</b>\n<size=22><color=#DCE8FF>{line}</color></size>";
    }

    static void Place(RectTransform rt, Vector2 pos, Vector2 size, float fontSize)
    {
        if (rt == null) return;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        foreach (var t in rt.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            t.enableAutoSizing = false;
            t.fontSize = fontSize;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.alignment = TextAlignmentOptions.Center;
            var tr = t.rectTransform;
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(12, 6); tr.offsetMax = new Vector2(-12, -6);
        }
    }

    // Title with a soft blue glow: a blurred halo behind the letters (two softened, thickened
    // copies of the text) and a wide light patch, gently pulsing.
    static void GlowTitle(Transform root)
    {
        var holder = UIKit.Rect("Txt_Title", root);
        holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(0.5f, 0.5f);
        holder.anchoredPosition = new Vector2(0, 190);
        holder.sizeDelta = new Vector2(1500, 170);

        var patch = UIKit.Rect("GlowPatch", holder).gameObject.AddComponent<Image>();
        patch.sprite = SoftSprite();
        patch.raycastTarget = false;
        patch.rectTransform.anchorMin = patch.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        patch.rectTransform.sizeDelta = new Vector2(1250, 260);

        // Halo: rings of faint copies around the letters add up to a soft blur
        var halo = UIKit.Rect("Halo", holder);
        UIKit.Stretch(halo);
        var haloGroup = halo.gameObject.AddComponent<CanvasGroup>();
        haloGroup.blocksRaycasts = false;
        foreach (var (radius, count, alpha) in new[] { (14f, 16, 0.05f), (8f, 12, 0.08f), (3.5f, 8, 0.14f) })
            for (int i = 0; i < count; i++)
            {
                float ang = (i + 0.5f * (radius > 5 ? 1 : 0)) / count * Mathf.PI * 2f;
                var c = TitleText(halo, "HaloCopy");
                c.color = new Color(0.36f, 0.62f, 1f, alpha);
                c.rectTransform.anchoredPosition = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * radius;
            }
        var face = TitleText(holder, "Text");
        face.color = new Color(0.94f, 0.97f, 1f);

        var pulse = holder.gameObject.AddComponent<TitleGlow>();
        pulse.patch = patch;
        pulse.halo = haloGroup;
    }

    static TextMeshProUGUI TitleText(RectTransform parent, string name)
    {
        var t = UIKit.Label(parent, Title, 92, Color.white, TextAlignmentOptions.Center, true, name);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.characterSpacing = 4f;
        UIKit.Stretch(t.rectTransform);
        return t;
    }

    static Sprite soft;
    static Sprite SoftSprite()
    {
        if (soft != null) return soft;
        soft = Resources.Load<Sprite>("UI/UI_Soft");
        if (soft != null) return soft;
        var tex = MakeSoftTexture();
        soft = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        return soft;
    }

    public static Texture2D MakeSoftTexture()
    {
        const int w = 256, h = 64;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f;
                float a = Mathf.Exp(-(dx * dx + dy * dy) * 3.2f);
                a = Mathf.Clamp01((a - 0.04f) / 0.96f);
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }
}
