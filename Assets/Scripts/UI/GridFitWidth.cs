using UnityEngine;
using UnityEngine.UI;

// Keeps a grid of buttons or colour chips as wide as the sidebar page when the sidebar is resized:
//  - grids with a fixed number of columns get wider or narrower cells
//  - colour chips keep their size and wrap, and the height follows the number of rows
[RequireComponent(typeof(GridLayoutGroup))]
public class GridFitWidth : MonoBehaviour
{
    GridLayoutGroup grid;
    LayoutElement element;
    ScrollRect scroll;

    void OnEnable() => Fit();
    void LateUpdate() => Fit();

    public void Fit()
    {
        if (grid == null)
        {
            grid = GetComponent<GridLayoutGroup>();
            element = GetComponent<LayoutElement>();
        }
        if (scroll == null) scroll = GetComponentInParent<ScrollRect>(true);
        if (scroll == null || scroll.viewport == null) return;

        // Measured from the visible page: the grid itself never gets narrower than its cells
        float width = scroll.viewport.rect.width - grid.padding.horizontal;
        for (var t = transform.parent; t != null && t != scroll.viewport; t = t.parent)
            if (t.TryGetComponent(out LayoutGroup g)) width -= g.padding.horizontal;
        if (width < 40f) return; // not laid out yet

        if (grid.constraint == GridLayoutGroup.Constraint.FixedColumnCount)
        {
            int n = Mathf.Max(1, grid.constraintCount);
            float cell = Mathf.Floor((width - grid.spacing.x * (n - 1)) / n);
            if (Mathf.Abs(cell - grid.cellSize.x) > 0.5f) grid.cellSize = new Vector2(cell, grid.cellSize.y);
            return;
        }

        if (element == null) return;
        int count = 0;
        foreach (Transform c in transform) if (c.gameObject.activeSelf) count++;
        int perRow = Mathf.Max(1, Mathf.FloorToInt((width + grid.spacing.x) / (grid.cellSize.x + grid.spacing.x)));
        int rows = Mathf.Max(1, Mathf.CeilToInt(count / (float)perRow));
        float height = rows * grid.cellSize.y + (rows - 1) * grid.spacing.y + grid.padding.vertical;
        if (Mathf.Abs(height - element.preferredHeight) > 0.5f) element.preferredHeight = element.minHeight = height;
    }
}
