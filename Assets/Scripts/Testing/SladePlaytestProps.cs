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
        var left = new List<string> { "WaterJar", "TeaTable", "TeaChair", "Bench", "Drum", "WaterTrough", "Lantern" };
        var spots = new List<Vector3> { Body.position }; spots.AddRange(w.Layout.Pois.OrderBy(p => Flat(p.pos, Body.position)).Select(p => p.pos));
        foreach (var s in spots)
        {
            if (left.Count == 0) break;
            Vector3 at = new Vector3(s.x, 0f, s.z); at.y = w.TerrainY(at); Put(at); w.StreamNow(at); yield return Game(0.8f);
            var all = FindObjectsByType<Transform>(FindObjectsSortMode.None);
            foreach (var name in left.ToArray())
            {
                var t = all.Where(x => x.name == "Props/" + name && Flat(x.position, at) < 120f).OrderBy(x => Flat(x.position, at)).FirstOrDefault();
                if (t == null) continue;
                left.Remove(name);
                Vector3 p = t.position, f = t.forward, r = t.right; bool tall = name == "Lantern";
                Put(p - r * (name == "WaterTrough" ? 0.9f : 1.3f) + (name == "WaterTrough" ? r * 0f - f * 2.2f : f * 0.2f)); Body.rotation = Quaternion.LookRotation(f); yield return Game(1f);
                Vector3 look = p + Vector3.up * (tall ? -0.4f : 0.7f) - r * 0.4f;
                yield return Tour(map + "_" + name, look + f * (tall ? 4.5f : 2.9f) + r * 1.1f + Vector3.up * (tall ? 0.2f : 1f), look);
                Note(map + " " + name + " at " + V(p));
            }
        }
        Expect(left.Count == 0, map + ": not found: " + string.Join(", ", left.ToArray()));
    }
}
#endif
