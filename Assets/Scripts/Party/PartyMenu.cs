using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>One small list to pick from (emotes, farm games, the result card): click or tap, a number key, or D-pad and A.</summary>
public partial class Party
{
    public bool MenuOpen { get; private set; }
    public readonly List<string> MenuItems = new List<string>();
    private Action closed;
    private Canvas menu; private RectTransform list; private Action<int> picked;
    private readonly List<Image> rows = new List<Image>();
    private int focus, openedFrame;

    /// <summary>title and items already translated, not shaped.</summary>
    public void OpenMenu(string title, List<string> items, Action<int> onPick, string big = null, string small = null, string close = "Close", Action onClose = null)
    {
        CloseMenu();
        MenuOpen = true; picked = onPick; closed = onClose; focus = 0; openedFrame = Time.frameCount;
        MenuItems.Clear(); MenuItems.AddRange(items); rows.Clear();
        menu = MenuKit.Canvas("Party Menu", transform, 61);
        MenuKit.Backdrop(menu.transform, 0.35f);
        list = MenuKit.Panel("List", menu.transform, 560f);
        list.GetComponent<VerticalLayoutGroup>().spacing = 6f;
        Line(MenuKit.Text(list, UiTheme.Heading, UiTheme.Accent, "Title"), title);
        if (big != null) Line(MenuKit.Text(list, 76f, UiTheme.Text, "Big"), big);
        if (small != null) Line(MenuKit.Text(list, UiTheme.Small, UiTheme.TextDim, "Small"), small);
        for (int i = 0; i <= items.Count; i++)
        {
            int k = i < items.Count ? i : -1;
            Image bg; MenuKit.Button(list, "Row", () => Pick(k), out bg);
            bg.gameObject.AddComponent<LayoutElement>().preferredHeight = 58f;
            var t = MenuKit.Text(bg.transform, UiTheme.Body, UiTheme.Text, "Label");
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = new Vector2(20f, 0f); t.rectTransform.offsetMax = new Vector2(-20f, 0f);
            Line(t, k < 0 ? Loc.Raw(close) : (k + 1) + "  " + items[k]);
            t.alignment = TextAlignmentOptions.Midline;
            rows.Add(bg);
        }
        Focus(0);
        if (UIManager.Instance != null) UIManager.Instance.SetExternalPanel(true);
    }

    private static void Line(TextMeshProUGUI t, string s) { t.alignment = TextAlignmentOptions.Center; t.text = Loc.Display(s); }

    private void Focus(int i)
    {
        focus = (i + rows.Count) % rows.Count;
        for (int k = 0; k < rows.Count; k++) MenuKit.RowStyle(rows[k], k == focus, GameSettings.HighContrast);
    }

    private void Pick(int k)
    {
        var p = picked;
        var c = closed;
        CloseMenu();
        if (k >= 0) p?.Invoke(k); else c?.Invoke();
    }

    public void CloseMenu()
    {
        if (!MenuOpen) return;
        MenuOpen = false;
        if (menu != null) Destroy(menu.gameObject);
        if (UIManager.Instance != null) UIManager.Instance.SetExternalPanel(false);
    }

    private void TickMenu()
    {
        if (!MenuOpen || Time.frameCount == openedFrame) return;
        int d = MenuNav.Digit(), v = MenuNav.Vertical();
        if (MenuNav.Back()) Pick(-1);
        else if (GameMenu.IsOpen) CloseMenu();
        else if (d >= 0 && d < MenuItems.Count) Pick(d);
        else if (v != 0) Focus(focus + v);
        else if (MenuNav.Confirm()) Pick(focus < MenuItems.Count ? focus : -1);
    }
}
