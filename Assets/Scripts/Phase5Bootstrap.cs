using UnityEngine;
using UnityEngine.SceneManagement;

// Phase 5 start-up. The layout is saved in the scenes (SceneUI / savedInScene); a scene without it
// still gets everything here:
//  - every scene gets the shared UI theme
//  - the workspace gets the studio extras (undo / redo, room, accessories, new panels)
public static class Phase5Bootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        bool workspace = Object.FindAnyObjectByType<StudioLightManager>() != null;
        if (workspace)
        {
            if (Object.FindAnyObjectByType<StudioHistory>() == null) SetupWorkspace();
            return; // WorkspaceExtrasUI applies the theme itself
        }

        foreach (var root in scene.GetRootGameObjects())
            foreach (var canvas in root.GetComponentsInChildren<Canvas>(true))
                if (canvas.isRootCanvas)
                {
                    MakeResponsive(canvas);
                    if (!canvas.TryGetComponent(out SceneUI _))
                    {
                        UITheme.Apply(canvas.transform);
                        UITheme.ApplySelectionColours(canvas.transform);
                    }
                    MenuScreens.Apply(canvas); // after the theme, so the title keeps its glow colours
                }
    }

    // Menus were laid out at 1920 x 1080 with a constant pixel size, so on bigger or Retina
    // screens they shrank. Scale them with the screen like the workspace does.
    public static void MakeResponsive(Canvas canvas)
    {
        if (canvas.renderMode == RenderMode.WorldSpace) return;
        var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
        if (scaler == null) scaler = canvas.gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();
        if (scaler.uiScaleMode == UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize) return;
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
    }

    static void SetupWorkspace()
    {
        var go = new GameObject("StudioExtras");
        // Order matters: the room resizes the floor before the UI reads it, and the
        // history must exist before the UI subscribes to it
        go.AddComponent<StudioRoom>();
        var props = go.AddComponent<StudioPropManager>();
        if (StudioLightManager.Instance != null) props.highlightMaterial = StudioLightManager.Instance.highlightMaterial;
        go.AddComponent<StudioHistory>();
        go.AddComponent<WorkspaceExtrasUI>();
    }
}
