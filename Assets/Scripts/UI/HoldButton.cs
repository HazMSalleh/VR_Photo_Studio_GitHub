using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>A button that reports whether it is being held down (for move / roll pads).</summary>
public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public bool Held { get; private set; }
    public void OnPointerDown(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) Held = true; }
    public void OnPointerUp(PointerEventData e) => Held = false;
    public void OnPointerExit(PointerEventData e) => Held = false;
    void OnDisable() => Held = false;
}
