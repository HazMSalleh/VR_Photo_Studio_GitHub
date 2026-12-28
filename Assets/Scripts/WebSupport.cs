using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

// Everything that behaves differently when the studio runs in a web browser.
// On desktop these members do nothing, so the desktop version is unchanged.
public static class WebSupport
{
#if UNITY_WEBGL
    public const bool IsWeb = true;
#else
    public const bool IsWeb = false;
#endif

    /// <summary>Mouse movement for turning the camera. Browsers report it in a different scale, so on web
    /// it is worked out from the pointer position (same feel on normal and Retina screens).</summary>
    public static void MouseAxes(out float x, out float y)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        float pixelRatio = Mathf.Max(1f, Screen.dpi / 96f);
        Vector3 d = Input.mousePositionDelta / pixelRatio * 0.05f;
        x = d.x;
        y = d.y;
#else
        x = Input.GetAxis("Mouse X");
        y = Input.GetAxis("Mouse Y");
#endif
    }

    /// <summary>The viewfinder texture asset stores linear 8-bit colours: dark areas get visible bands and
    /// saved photos come out darker than the viewfinder. On web use an sRGB copy instead.</summary>
    public static void UseSrgbViewfinder(Camera camera, RectTransform viewfinder)
    {
#if UNITY_WEBGL
        var old = camera != null ? camera.targetTexture : null;
        var image = viewfinder != null ? viewfinder.GetComponent<UnityEngine.UI.RawImage>() : null;
        if (old == null || old.sRGB || image == null || image.texture != old) return;
        var rt = new RenderTexture(old.width, old.height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "CameraView_sRGB" };
        rt.Create();
        camera.targetTexture = rt;
        image.texture = rt;
#endif
    }

    /// <summary>Rewrites "save to Desktop" texts, because a browser downloads the photo instead.</summary>
    public static string Text(string s)
    {
#if UNITY_WEBGL
        if (string.IsNullOrEmpty(s)) return s;
        return s.Replace("Save to Desktop", "Download Photo")
                .Replace("saves it to your Desktop, then shows it for review", "shows it for review, where you can download it")
                .Replace("save it to the Desktop", "download it");
#else
        return s;
#endif
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void VRPS_DownloadPng(byte[] data, int length, string fileName);
    [DllImport("__Internal")] static extern void VRPS_FixStuckKeys();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init() => VRPS_FixStuckKeys();

    public static void DownloadPng(byte[] png, string fileName) => VRPS_DownloadPng(png, png.Length, fileName);
#else
    public static void DownloadPng(byte[] png, string fileName) =>
        Debug.Log($"WebSupport: {fileName} would be downloaded by the browser.");
#endif
}
