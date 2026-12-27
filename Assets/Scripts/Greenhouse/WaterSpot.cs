using UnityEngine;

public enum WaterPart { Tank, Filter, Feed, Panel, Valve }

/// <summary>A part of the greenhouse water you walk up to: E fills, cleans, turns the tap or opens the panel.</summary>
public class WaterSpot : Interactable
{
    public GreenhouseWater water; public WaterPart part; public int bed;

    public static WaterSpot Make(GreenhouseWater w, WaterPart part, Transform parent, string name, Vector3 centre, Vector3 size, int bed = -1)
    {
        var go = new GameObject(name) { layer = 7 }; go.transform.SetParent(parent, false); go.transform.localPosition = centre;
        go.AddComponent<BoxCollider>().size = size;
        var s = go.AddComponent<WaterSpot>(); s.water = w; s.part = part; s.bed = bed; return s;
    }

    private static string Pct(float v) => Mathf.RoundToInt(Mathf.Clamp01(v) * 100f) + "%";

    public override string InteractionPrompt
    {
        get
        {
            if (water == null || water.Sim == null) return ""; var s = water.Sim; string t;
            switch (part)
            {
                case WaterPart.Tank: t = Loc.Raw(s.filling ? "[E] Stop filling" : "[E] Fill the tank") + " (" + WaterPanel.SourceName(s.source) + ")\n" + Loc.Raw("Tank") + ": " + Pct(s.tank / WaterSim.TankM3); break;
                case WaterPart.Filter: t = Loc.Raw("[E] Clean the filter") + "\n" + Loc.Raw("Clogged") + ": " + Pct(s.clog); break;
                case WaterPart.Feed: t = Loc.Raw("[E] Add fertiliser") + ": " + WaterPanel.Money(GreenhouseWater.FeedPrice) + "\n" + Loc.Raw("In the drum") + ": " + Pct(s.feed); break;
                case WaterPart.Panel: t = Loc.Raw("[E] Greenhouse water"); break;
                default: var b = s.beds[bed]; t = Loc.Raw(b.open ? "[E] Close the valve" : "[E] Open the valve") + "\n" + water.BedName(bed) + ": " + Pct(b.moist) + " " + Loc.Raw(WaterPanel.BandName(b)); break;
            }
            return Loc.Display(t);
        }
    }

    public override void Interact()
    {
        if (water == null) return;
        base.Interact();
        if (part == WaterPart.Panel) { if (UIManager.Instance != null) UIManager.Instance.ShowWaterUI(water); return; }
        string why = water.Do(part == WaterPart.Tank ? "fill" : part == WaterPart.Filter ? "clean" : part == WaterPart.Feed ? "feed" : "valve", bed);
        if (why != null) { if (UIManager.Instance != null) UIManager.Instance.ShowAlertMessage(Loc.T(why)); }
        else if (part == WaterPart.Filter) FarmFx.Hit(FxHit.Water, transform.position + Vector3.down * 0.2f);
    }
}
