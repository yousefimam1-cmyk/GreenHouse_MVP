using System;
using UnityEngine;

/// <summary>
/// A feature's page in the farm menu (collection book, learn cards), seen from the feature: open, close, is it open, and
/// what it says as plain text. The page itself is drawn by FarmInfoScreen like every other one.
/// </summary>
public class PagePanel
{
    private readonly FarmInfoScreen.Page page;
    private readonly Func<string> text;
    public PagePanel(FarmInfoScreen.Page page, Func<string> text) { this.page = page; this.text = text; }

    public bool IsOpen => FarmInfoScreen.Instance != null && FarmInfoScreen.Instance.Open == page;
    public void Open() { if (FarmInfoScreen.Instance != null) FarmInfoScreen.Instance.Show(page); }
    public void Close() { if (IsOpen) FarmInfoScreen.Instance.Close(); }
    /// <summary>The page's words, unshaped (tests and logs).</summary>
    public string LastText => text();
}
