using UnityEngine;

/// <summary>
/// "Next up": always the closest reward (a crop star, a farm level, a collection set, the trader). The HUD goal line shows
/// it when there is no mission; during missions it shows now and then as a quiet status line.
/// </summary>
[MazraaSystem(84)]
public class NextUp : MonoBehaviour
{
    /// <summary>The robot: show the line now.</summary>
    public static bool Always;
    private static readonly System.Func<string> Peek = () =>
    {
        if (!Always && Time.unscaledTime % 120f < 105f) return null;   // 15 seconds every two minutes
        string icon; float p;
        var mm = MissionManager.Instance;
        if (mm == null || mm.AllDone || mm.Current == null) return null;   // the goal line already says it
        string s = Line(out icon, out p);
        return s == "" ? null : Loc.Display(Loc.Raw("Next up") + ": " + s);
    };

    private void Start() { if (!HudLines.Status.Contains(Peek)) HudLines.Status.Add(Peek); HudLines.Now(Peek, 1); }
    private void OnDestroy() => HudLines.Status.Remove(Peek);

    /// <summary>Translated, not shaped. progress 0..1, -1 = none.</summary>
    public static string Line(out string icon, out float progress)
    {
        icon = "flag"; progress = -1f;
        float best = 0f; string text = "";
        var m = CropMastery.Instance;
        if (m != null)
            foreach (var c in FarmLife.Data.mastery.crops)
            {
                int stars = m.Stars(c.id);
                if (stars >= CropMastery.MaxStars || m.Kg(c.id) <= 0f) continue;
                float need = CropMastery.Thresholds(c.id)[stars], done = m.Kg(c.id) / need;
                if (done <= best) continue;
                best = done; progress = done; icon = "medal_gold";
                text = Loc.Raw("{0} kg more {1} star").Replace("{0}", Mathf.CeilToInt(need - m.Kg(c.id)).ToString("N0")).Replace("{1}", CropMastery.Name(c.id));
            }
        var set = RareCrops.Instance != null ? RareCrops.Instance.NextSet() : (0, null);
        if (set.Item2 != null && set.Item1 == 1 && best < 0.9f) { best = 0.9f; progress = -1f; icon = "plus"; text = Loc.Raw("One more find wins a decoration"); }
        var t = TravellingTrader.Instance;
        if (t != null && t.Here && best < 0.8f) { progress = -1f; icon = "shop_bench"; return Loc.Raw("Visit the trader at your gate"); }
        if (text != "") return text;
        if (set.Item2 != null) { icon = "plus"; return Loc.Raw("{0} more finds win decor").Replace("{0}", set.Item1.ToString()); }
        return Loc.Raw("Harvest a ripe crop");
    }
}
