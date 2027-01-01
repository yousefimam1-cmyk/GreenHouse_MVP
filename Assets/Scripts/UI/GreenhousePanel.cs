using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The greenhouse control station: one row per module with its state, in the same list style as every other menu
/// (arrows / D-pad, Enter / A, mouse). Enter tunes the selected module and moves on to the next one that needs it.
/// Replaces the scene's old teal "Statistics" sheet. UIManager opens and closes it.
/// </summary>
public class GreenhousePanel
{
    public static readonly ModuleType[] Modules = { ModuleType.Irrigation, ModuleType.Nutrient, ModuleType.Energy, ModuleType.ClimateControl, ModuleType.Health, ModuleType.YieldProjection };
    private static readonly string[] Names = { "Water", "Nutrient", "Energy", "Climate Control", "Health", "Yield Projection" };

    private readonly Canvas canvas;
    private readonly MenuList list;
    private GreenhouseManager greenhouse;
    private int openedFrame;

    public bool IsOpen => greenhouse != null;
    public MenuList List => list;

    public GreenhousePanel(Transform host)
    {
        canvas = MenuKit.Canvas("Greenhouse UI", host, 60);
        MenuKit.Backdrop(canvas.transform, 0.45f);
        list = new MenuList(canvas.transform, 760f);
        canvas.gameObject.SetActive(false);
    }

    public void Open(GreenhouseManager gh)
    {
        if (greenhouse == null) UiSounds.Play("ui_open");
        greenhouse = gh;
        openedFrame = Time.frameCount;
        canvas.gameObject.SetActive(true);
        Rebuild(0);
    }

    public void Close()
    {
        if (greenhouse != null) UiSounds.Play("ui_back");
        greenhouse = null;
        canvas.gameObject.SetActive(false);
    }

    public void Refresh() { if (IsOpen) list.Refresh(); }

    /// <summary>First module after this one that still needs tuning (wraps round), or -1.</summary>
    public static int NextToTune(GreenhouseManager gh, int from)
    {
        for (int i = 0; i < Modules.Length; i++)
        {
            int k = (from + i) % Modules.Length;
            if (!gh.IsModuleOptimized(Modules[k])) return k;
        }
        return -1;
    }

    private void Rebuild(int from)
    {
        var rows = new List<MenuRow>();
        for (int i = 0; i < Modules.Length; i++)
        {
            int k = i;
            rows.Add(new MenuRow
            {
                label = () => Label(k),
                value = () => greenhouse != null && greenhouse.IsModuleOptimized(Modules[k])
                    ? "<color=" + UiTheme.GoodHex + ">" + Loc.T("Good") + "</color>" : Loc.T(Modules[k] == ModuleType.Irrigation ? "Open" : "Tune"),
                enabled = () => greenhouse != null && (Modules[k] == ModuleType.Irrigation || !greenhouse.IsModuleOptimized(Modules[k])),
                confirm = () => Tune(k),
            });
        }
        list.Show(Title, rows, () => Loc.T("[Enter] Tune   [Esc] Close"), Mathf.Max(0, NextToTune(greenhouse, from)));
    }

    private string Title() => greenhouse == null ? "" : MenuKit.Title(greenhouse.HasCustomName ? Loc.Display(greenhouse.DisplayName) : Loc.T("Greenhouse"));

    private static string Label(int i)
    {
        string partner = GameHUD.PartnerName(Modules[i]), name = Loc.T(Names[i]);
        if (partner == "") return name;
        partner = "<size=72%><alpha=#99>" + Loc.Display(partner) + "<alpha=#FF></size>";
        return Loc.IsArabic ? partner + "   " + name : name + "   " + partner;   // shaped text is in screen order
    }

    private void Tune(int i)
    {
        if (greenhouse == null || UIManager.Instance == null) return;
        if (Modules[i] == ModuleType.Irrigation) { UIManager.Instance.ShowWaterUI(greenhouse.Water); return; }   // water has a page of its own
        UIManager.Instance.OptimizeButtonCallback(Modules[i].ToString());
        int next = NextToTune(greenhouse, i);
        if (next >= 0) list.Select(next); else list.Refresh();
    }

    public void Tick()
    {
        if (IsOpen && Time.frameCount != openedFrame && !GameMenu.IsOpen) list.HandleInput();
    }
}
