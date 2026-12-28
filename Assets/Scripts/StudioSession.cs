using UnityEngine;

public enum StudioMode
{
    Sandbox,
    Tutorial
}

// Holds the choices made before entering the workspace (survives scene loads because it is static).
public static class StudioSession
{
    public static StudioMode CurrentMode = StudioMode.Sandbox;

    public static void SetMode(string modeName)
    {
        if (!string.IsNullOrEmpty(modeName) &&
            System.Enum.TryParse(modeName, true, out StudioMode parsed))
        {
            CurrentMode = parsed;
        }
        else
        {
            Debug.LogWarning($"Unknown mode '{modeName}', defaulting to Sandbox.");
            CurrentMode = StudioMode.Sandbox;
        }
    }
}
