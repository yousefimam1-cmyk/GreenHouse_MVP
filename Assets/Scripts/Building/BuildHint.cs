using System.Collections.Generic;
using System.Text;

/// <summary>How to get a building material that is missing: where it is made and from what, or what to gather it from (recipes and spots of the crafting system).</summary>
public static class BuildHint
{
    /// <summary>One translated line (not shaped), "" when there is nothing to say (riyals, unknown item).</summary>
    public static string For(string item)
    {
        if (string.IsNullOrEmpty(item) || !BuildWallet.UsesItems) return "";
        string name = BuildData.ItemName(item), how = How(item, true);
        return how.Length == 0 ? name + ": " + Loc.Raw("ask at the shop and the market") : name + ": " + how;
    }

    private static string How(string item, bool deep)
    {
        foreach (var r in CraftData.Recipes)
        {
            if (r.output != item || !Regions.Allows(r.regions) || r.inputs == null) continue;
            var sb = new StringBuilder();
            if (r.unlock != null && r.unlock.count > 0 && !string.IsNullOrEmpty(r.unlock.id) && CraftStore.Done(r.unlock.type, r.unlock.id) < r.unlock.count)
                return string.Format(Loc.Raw(r.unlock.type == "craft" ? "you learn it after making {0} x {1}" : "you learn it after gathering {0} x {1}"), r.unlock.count, Names(r.unlock.id.Split('|'))) + (deep ? Source(r.unlock.id.Split('|')[0]) : "");
            sb.Append(Loc.Raw("make it")).Append(" (").Append(r.ByHand ? Loc.Raw("by hand, crafting page") : CraftPage.StationName(r.station)).Append("): ");
            string missing = null;
            for (int i = 0; i < r.inputs.Length; i++)
            {
                var c = r.inputs[i];
                if (i > 0) sb.Append(" + ");
                sb.Append(c.n.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)).Append(' ').Append(Names(c.any));
                int have = 0; foreach (var id in c.any) have += CraftStore.Have(id);
                if (missing == null && have < c.n) missing = c.any[0];
            }
            return sb + (deep && missing != null ? Source(missing) : "");
        }
        return Gather(item);
    }

    /// <summary>" · Clay: dig at a clay bank (shovel)" for the first input you don't have.</summary>
    private static string Source(string item) { string g = item == "water" ? Loc.Raw("fill the bucket at the well") : Gather(item); return g.Length == 0 ? "" : "  ·  " + CraftData.Name(item) + ": " + g; }

    private static string Names(string[] ids) { var l = new List<string>(); foreach (var id in ids) l.Add(CraftData.Name(id)); return string.Join(" / ", l.ToArray()); }

    private static string ToolName(string t) { string key = "tool:" + t; return Loc.IsArabic ? Loc.Raw(key) : t; }   // keys tool:shovel ... in 89b_building.json

    private static string Gather(string item)
    {
        var l = new List<string>();
        foreach (var n in CraftData.Nodes)
        {
            if (n.yields == null || !Regions.Allows(n.regions) || l.Count >= 2) continue;
            foreach (var y in n.yields)
                if (y.item == item && y.chance > 0.5f) { l.Add(CraftData.Pick(n.nameEn, n.nameAr, n.nameEg) + (string.IsNullOrEmpty(n.tool) ? "" : " (" + ToolName(n.tool) + ")")); break; }
        }
        return l.Count == 0 ? "" : Loc.Raw("gather it from") + " " + string.Join(", ", l.ToArray());
    }
}
