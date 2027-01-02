#if UNITY_5_3_OR_NEWER
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Scenario "props7": one picture of each new yard prop beside the player, on both maps.</summary>
public partial class SladePlaytest
{
    private IEnumerator PropsBody(string map)
    {
        yield return CloseAll(); Fast(); var w = OpenWorld.Instance; var c = WorldClock.Instance; c.ApplyRemote(c.Day, 0.2f, Weather.Sunny);
        var left = new List<string> { "WaterJar", "TeaTable", "TeaChair", "Bench", "Drum", "WaterTrough", "Lantern", "ToolRack", "TyreStack", "Sacks", "DrumRed", "Bale", "Sheaf", "Stall", "Tent", "Crates", "Cart", "FuelPump", "Node_rock", "Node_loose_stone", "ShopShelf", "Manger", "Pallet", "Coop", "WashLine", "Beehive", "Node_deadwood", "Node_twigs", "Node_clay_bank", "Node_salt_crust" };
        var spots = new List<Vector3> { Body.position }; var g = GatherNodes.Instance; spots.AddRange(w.Layout.Pois.OrderBy(p => Flat(p.pos, Body.position)).Select(p => p.pos));
        if (g != null) foreach (var id in new[] { "rock", "loose_stone", "deadwood", "twigs", "clay_bank", "salt_crust" }) { var n = g.Near(Body.position, 600f, id).FirstOrDefault(); if (n != null) spots.Insert(1, n.pos); }
        foreach (var s in spots)
        {
            if (left.Count == 0) break;
            Vector3 at = new Vector3(s.x, 0f, s.z); at.y = w.TerrainY(at); Put(at); w.StreamNow(at); yield return Game(spots.IndexOf(s) <= 2 ? 6f : 0.8f);   // gathering spots stream in one cell a step
            var all = FindObjectsByType<Transform>(FindObjectsSortMode.None);
            foreach (var name in left.ToArray())
            {
                var t = all.Where(x => x != null && x.name == "Props/" + name && Flat(x.position, at) < 120f).OrderBy(x => Flat(x.position, at)).FirstOrDefault();
                if (t == null && g != null && name.StartsWith("Node_"))
                {
                    var near = g.Near(at, 120f, name.Substring(5)); var shown = near.FirstOrDefault(k => k.go != null);
                    if (shown != null) t = shown.go.transform;
                    else Note(name + ": " + near.Count + " spots near " + V(at) + ", seed " + g.Seed + ", shown " + g.LiveCount);
                }
                if (t == null) continue;
                left.Remove(name);
                Vector3 p = t.position, f = t.forward; bool tall = name == "Lantern";
                Vector3 look = p + Vector3.up * (tall ? -0.4f : 0.7f), from = look; float far = tall ? 4.5f : name == "WaterJar" ? 2.2f : name == "Tent" || name == "WashLine" ? 8f : name == "Stall" ? 5f : name == "Cart" || name == "Bale" || name == "Sheaf" ? 4.2f : 2.9f;
                foreach (float turn in new[] { 20f, -35f, 75f, -90f, 135f, -150f, 180f })   // the first side with a clear view
                {
                    from = look + Quaternion.Euler(0f, turn, 0f) * f * far + Vector3.up * (tall ? 0.2f : 1f);
                    Vector3 d = from - look; if (!Physics.Raycast(look + d.normalized * 0.8f, d.normalized, d.magnitude - 0.8f, ~0, QueryTriggerInteraction.Ignore)) break;
                }
                Vector3 side = Vector3.Cross(Vector3.up, (from - look).normalized).normalized; Put(p + side * (name == "WaterTrough" ? 2.4f : 1.2f)); Body.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(from - p, Vector3.up)); yield return Game(0.6f);
                if (t == null) continue;
                yield return Tour(map + "_" + name, from, look);
                if (name == "Sacks" || name == "Crates" || name == "Bale") { c.ApplyRemote(c.Day, 0.47f, Weather.Sunny); yield return Game(1f); yield return Tour(map + "_" + name + "_sunset", from, look); c.ApplyRemote(c.Day, 0.2f, Weather.Sunny); }
                if (name == "TeaTable")   // scale: a standing person beside the table and chairs
                {
                    Put(p + side * 1.1f); yield return Game(0.6f);
                    yield return Tour(map + "_scale", p + Vector3.Cross(Vector3.up, side) * 3.6f + Vector3.up * 1.2f, p + side * 0.4f + Vector3.up * 0.8f);
                }
                if (name == "Stall" || name == "Tent")   // the cloth from underneath
                    yield return Tour(map + "_" + name + "_below", p + f * 0.9f + Vector3.up * 0.6f, p - f * 0.2f + Vector3.up * 2.4f);
                Note(map + " " + name + " at " + V(p));
            }
        }
        Expect(left.Count == 0, map + ": not found: " + string.Join(", ", left.ToArray()));
    }
}
#endif
