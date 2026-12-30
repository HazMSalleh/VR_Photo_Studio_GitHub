using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// A grip on the edge or corner of a panel. Drag it to change the panel's size, double-click it to
// put the normal size back. WorkspaceLayout decides what the drag does.
public class ResizeHandle : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
{
    /// <summary>The drag starts: remember the size.</summary>
    public Action began;
    /// <summary>Total movement since the drag started, in canvas units (x = right, y = up).</summary>
    public Action<Vector2> moved;
    /// <summary>The drag ended: save the size.</summary>
    public Action ended;
    public Action resetSize;

    Graphic[] grips;
    Canvas canvas;
    bool hover, dragging;

    void OnEnable()
    {
        canvas = GetComponentInParent<Canvas>();
        grips = Array.FindAll(GetComponentsInChildren<Graphic>(true), g => g.gameObject != gameObject);
        hover = dragging = false;
        Paint();
    }

    void Paint()
    {
        if (grips == null) return;
        var c = hover || dragging ? UITheme.Accent : new Color(UITheme.TextDim.r, UITheme.TextDim.g, UITheme.TextDim.b, 0.6f);
        foreach (var g in grips) g.color = c;
    }

    public void OnPointerEnter(PointerEventData e) { hover = true; Paint(); }
    public void OnPointerExit(PointerEventData e) { hover = false; Paint(); }

    public void OnBeginDrag(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left) return;
        dragging = true;
        Paint();
        began?.Invoke();
    }

    public void OnDrag(PointerEventData e)
    {
        if (!dragging) return;
        float scale = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
        moved?.Invoke((e.position - e.pressPosition) / Mathf.Max(0.01f, scale));
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (!dragging) return;
        dragging = false;
        Paint();
        ended?.Invoke();
    }

    // The normal drag threshold is kept, so a double-click still counts when the hand moves a little
    public void OnPointerClick(PointerEventData e)
    {
        if (!e.dragging && e.clickCount == 2) resetSize?.Invoke();
    }
}
