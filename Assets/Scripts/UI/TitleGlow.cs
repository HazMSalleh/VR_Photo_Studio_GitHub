using UnityEngine;
using UnityEngine.UI;

/// <summary>Slow "breathing" of the title glow.</summary>
public class TitleGlow : MonoBehaviour
{
    public Image patch;
    public CanvasGroup halo;

    void Update()
    {
        float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 1.6f);
        var c = UITheme.Accent;
        if (patch != null) patch.color = new Color(c.r, c.g, c.b, Mathf.Lerp(0.10f, 0.20f, k));
        if (halo != null) halo.alpha = Mathf.Lerp(0.65f, 1f, k);
    }
}
