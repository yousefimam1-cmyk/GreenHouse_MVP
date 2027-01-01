using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>A small card with up to five buttons (mouse, touch, keys 1-5 / gamepad): the away card and the trader's goods.</summary>
public class ChoiceCard : MonoBehaviour
{
    public static ChoiceCard Instance { get; private set; }
    public bool IsOpen => root != null && root.activeSelf;
    public string Text { get; private set; } = "";
    public int Choices => actions.Count;

    private GameObject root;
    private readonly List<Action> actions = new List<Action>();
    private int sel, opened;
    private readonly List<Image> plates = new List<Image>();

    public static ChoiceCard Get()
    {
        if (Instance == null) Instance = new GameObject("Choice card").AddComponent<ChoiceCard>();
        return Instance;
    }

    /// <summary>Texts translated, not shaped. The last button closes the card and is what Esc does.</summary>
    public void Show(string title, string body, string[] labels, Action[] acts)
    {
        Close();
        root = MenuKit.Canvas("Choice card canvas", transform, 62).gameObject;
        MenuKit.Backdrop(root.transform, 0.4f);
        var panel = MenuKit.Panel("Panel", root.transform, 760f);
        Label(MenuKit.Text(panel, UiTheme.Heading, UiTheme.Accent, "Title"), title);
        Label(MenuKit.Text(panel, UiTheme.Body, UiTheme.Text, "Body"), body);
        actions.Clear(); plates.Clear(); sel = 0; opened = Time.frameCount; Text = title + "\n" + body;
        for (int i = 0; i < labels.Length; i++)
        {
            int at = i; Image bg;
            MenuKit.Button(panel, "Choice " + i, () => Pick(at), out bg);
            var t = MenuKit.Text(bg.transform, UiTheme.Body, UiTheme.Text, "Label"); Label(t, labels[i]); t.alignment = TextAlignmentOptions.Center; MenuKit.Stretch(t.rectTransform, 6f);
            var le = bg.gameObject.AddComponent<LayoutElement>(); le.minHeight = le.preferredHeight = TouchInput.Available ? TouchUi.RowHeight(56f) : 56f;
            actions.Add(acts[i]); plates.Add(bg); Text += "\n" + labels[i];
        }
        Paint();
        root.SetActive(true);
        if (UIManager.Instance != null) UIManager.Instance.SetExternalPanel(true);
    }

    private static void Label(TextMeshProUGUI t, string s) { Loc.ApplyFont(t); t.text = Loc.Display(s); t.alignment = Loc.IsArabic ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft; }
    private void Paint() { for (int i = 0; i < plates.Count; i++) MenuKit.RowStyle(plates[i], i == sel, GameSettings.HighContrast); }

    public void Pick(int i)
    {
        if (!IsOpen || i < 0 || i >= actions.Count) return;
        var a = actions[i]; Close(); a?.Invoke();
    }

    public void Close()
    {
        if (!IsOpen) return;
        root.SetActive(false); Destroy(root); root = null;
        if (UIManager.Instance != null) UIManager.Instance.SetExternalPanel(false);
    }

    private void Update()
    {
        if (!IsOpen || Time.frameCount == opened) return;
        if (MenuNav.Back()) { Pick(actions.Count - 1); return; }
        int move = MenuNav.Vertical(), digit = MenuNav.Digit();
        if (move != 0) { sel = (sel + (move > 0 ? 1 : -1) + actions.Count) % actions.Count; Paint(); }
        if (digit >= 0 && digit < actions.Count) Pick(digit);
        else if (MenuNav.Confirm()) Pick(sel);
    }
}
