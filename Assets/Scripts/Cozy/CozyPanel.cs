using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Small text panel built in code (title, lines, footer) used by the cozy features (look, quests, book, learn).
/// Lines are passed already translated (Loc.Raw) and shaped here line by line; only one cozy panel is open at a time.
/// </summary>
public class CozyPanel
{
    private static readonly List<CozyPanel> all = new List<CozyPanel>();

    public bool IsOpen { get; private set; }
    public int OpenedFrame { get; private set; }
    /// <summary>Last shown text (unshaped), for tests and logs.</summary>
    public string LastText { get; private set; } = "";

    private readonly GameObject root;
    private readonly TextMeshProUGUI title, body, footer;

    public CozyPanel(Transform host, string name, float width = 780f)
    {
        root = MenuKit.Canvas(name, host, 61).gameObject;
        MenuKit.Backdrop(root.transform, 0.45f);
        var panel = MenuKit.Panel("Panel", root.transform, width + 120f);
        title = MenuKit.Text(panel, UiTheme.Heading, UiTheme.Accent, "Title");
        body = MenuKit.Text(panel, UiTheme.Body, UiTheme.Text, "Body");
        body.richText = false;   // names and notes are shown as they are
        body.lineSpacing = 10f;
        footer = MenuKit.Text(panel, UiTheme.Small, UiTheme.TextDim, "Footer");
        root.SetActive(false);
        all.Add(this);
    }

    public void Open()
    {
        if (IsOpen || root == null) return;
        all.RemoveAll(p => p.root == null);
        foreach (var p in all.ToArray()) if (p != this && p.IsOpen) p.Close();
        IsOpen = true;
        OpenedFrame = Time.frameCount;
        root.SetActive(true);
        if (UIManager.Instance != null) UIManager.Instance.SetExternalPanel(true);
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        if (root != null) root.SetActive(false);
        if (UIManager.Instance != null) UIManager.Instance.SetExternalPanel(false);
    }

    /// <summary>Esc / Tab pressed (not on the frame the panel opened).</summary>
    public bool CloseRequested => IsOpen && Time.frameCount != OpenedFrame && CozyKeys.Down("esc");

    /// <summary>Show translated (unshaped) text.</summary>
    public void Show(string titleText, List<string> lines, string footerText)
    {
        LastText = titleText + "\n" + string.Join("\n", lines.ToArray()) + "\n" + footerText;
        if (title == null) return;
        foreach (var t in new[] { title, body, footer }) Loc.ApplyFont(t);
        title.text = "<b>" + Loc.Display(titleText) + "</b>";
        var shaped = new List<string>();
        foreach (var l in lines) shaped.Add(Loc.Display(CozyKeys.PadLabels(l)));
        body.text = string.Join("\n", shaped.ToArray());
        string keys = Loc.Display(CozyKeys.PadLabels(footerText));
        if (TouchInput.Active) keys = Glyphs.Apply(keys);   // a phone has no keys: they become buttons (TouchPrompt)
        footer.text = UiKit.Keycaps(keys);
        var a = Loc.IsArabic ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft;
        title.alignment = body.alignment = footer.alignment = a;
    }
}
