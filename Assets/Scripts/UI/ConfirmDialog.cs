using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Modal "Are you sure?" pop-up. Built on first use on the main canvas.
public class ConfirmDialog : MonoBehaviour
{
    static ConfirmDialog instance;

    TextMeshProUGUI title, message;
    Button confirm, cancel;
    Action onConfirm;

    public static bool IsOpen => instance != null && instance.gameObject.activeSelf;

    public static void Show(string titleText, string messageText, string confirmText, Action confirmed, bool danger = true)
    {
        if (instance == null) instance = Build();
        if (instance == null) { confirmed?.Invoke(); return; }
        instance.title.text = titleText;
        instance.message.text = messageText;
        UIKit.SetText(instance.confirm, confirmText);
        UITheme.StyleButton(instance.confirm, danger ? UITheme.ButtonStyle.Danger : UITheme.ButtonStyle.Primary);
        if (danger && instance.confirm.targetGraphic is Image img) img.color = UITheme.Danger;
        foreach (var t in instance.confirm.GetComponentsInChildren<TextMeshProUGUI>(true)) t.color = Color.white;
        instance.onConfirm = confirmed;
        instance.transform.SetAsLastSibling();
        instance.gameObject.SetActive(true);
    }

    static ConfirmDialog Build()
    {
        Canvas canvas = null;
        foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
            if (c.isRootCanvas && (canvas == null || c.sortingOrder > canvas.sortingOrder)) canvas = c;
        if (canvas == null) return null;

        var root = UIKit.Box("ConfirmDialog", canvas.transform, new Color(0f, 0f, 0f, 0.6f), false);
        UIKit.Stretch(root.rectTransform);
        var d = root.gameObject.AddComponent<ConfirmDialog>();

        var card = UIKit.Box("Card", root.transform, UITheme.Surface);
        UIKit.Place(card.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560, 260));
        var v = UIKit.VBox(card.rectTransform, 14, 28);
        v.childAlignment = TextAnchor.UpperLeft;

        d.title = UIKit.Label(card.transform, "", 26, UITheme.Text, TextAlignmentOptions.MidlineLeft, true, "Txt_Title");
        UIKit.Layout(d.title.gameObject, 36);
        d.message = UIKit.Label(card.transform, "", 18, UITheme.TextDim, TextAlignmentOptions.TopLeft, false, "Txt_Message");
        UIKit.Layout(d.message.gameObject, 80, -1, -1, 1);

        var row = UIKit.HRow("Row_Buttons", card.transform, 46, 12);
        UIKit.Spacer(row, 0);
        row.GetChild(0).GetComponent<LayoutElement>().flexibleWidth = 1;
        d.cancel = UIKit.Button(row, "Cancel", d.Cancel, UITheme.ButtonStyle.Secondary, 46, 150, "Btn_DialogCancel");
        d.confirm = UIKit.Button(row, "OK", d.Confirm, UITheme.ButtonStyle.Danger, 46, 170, "Btn_DialogConfirm");

        root.gameObject.SetActive(false);
        return d;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) Cancel();
        else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Confirm();
    }

    void Confirm()
    {
        var a = onConfirm;
        onConfirm = null;
        gameObject.SetActive(false);
        a?.Invoke();
    }

    void Cancel()
    {
        onConfirm = null;
        gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
