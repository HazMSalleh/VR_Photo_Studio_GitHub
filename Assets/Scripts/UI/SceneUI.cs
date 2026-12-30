using UnityEngine;

// Marks a control that is saved in the scene. When the workspace opens, UIKit looks for a marked
// child with the right name and connects it to the code instead of creating a new one, so
// position, size, colour and text can be edited in the Scene view.
[DisallowMultipleComponent]
public class SceneUI : MonoBehaviour
{
    /// <summary>Already connected since the scene was opened (not saved).</summary>
    [System.NonSerialized] public bool claimed;
    /// <summary>It came from the scene, so its look is kept (false while it is first being made).</summary>
    [System.NonSerialized] public bool kept;

    /// <summary>The next saved child with this name that is not connected yet, or null.</summary>
    public static RectTransform Claim(string name, Transform parent)
    {
        if (parent == null) return null;
        for (int i = 0; i < parent.childCount; i++)
        {
            var c = parent.GetChild(i);
            if (c.name != name || !c.TryGetComponent(out SceneUI s) || s.claimed) continue;
            s.claimed = s.kept = true;
            return (RectTransform)c;
        }
        return null;
    }

    /// <summary>True when this object came from the scene: its look and layout are kept as edited.</summary>
    public static bool Kept(Component c) => c != null && c.TryGetComponent(out SceneUI s) && s.kept;

    public static T Need<T>(GameObject go) where T : Component =>
        go.TryGetComponent(out T c) ? c : go.AddComponent<T>();
}
