#if UNITY_5_3_OR_NEWER
using System.Collections;
using UnityEngine;

/// <summary>Pictures of the buildings at eye height, by day and at sunset: the farm house, the yard gate, the village street, the town (scenario "houses").</summary>
public partial class SladePlaytest
{
    private IEnumerator HouseViews(string map)
    {
        var ow = OpenWorld.Instance; Need(ow != null && ow.IsBuilt, "the open world is not built"); var c = WorldClock.Instance;
        var yard = FarmYard.Instance; var village = ow.Layout.Poi("village"); var town = ow.Layout.Poi("town");
        foreach (float t in new[] { 0.34f, 0.71f })
        {
            c.ApplyRemote(c.Day, t, Weather.Sunny); string m = "hv_" + map + "_" + (t < 0.5f ? "day" : "set") + "_";
            if (yard != null)
            {
                ow.StreamNow(yard.transform.position); yield return Game(2f);
                yield return Tour(m + "farmhouse", yard.View + Vector3.up * 1.7f, yard.LookAt);
                Vector3 g = new Vector3(3f, 1.7f, FarmPlan.GateZ + 13f); yield return Tour(m + "gate", g, new Vector3(-3f, 2f, FarmPlan.GateZ - 4f));
            }
            foreach (var p in new[] { village, town })
            {
                if (p == null) continue; Vector3 at = ow.OnGround(p.pos); ow.StreamNow(at); yield return Game(2.5f); string n = m + p.id;
                for (int a = 0; a < 3; a++)
                {
                    Vector3 d = Quaternion.Euler(0f, a * 120f + 8f, 0f) * Vector3.forward, from = ow.OnGround(at + d * (p.id == "town" ? 30f : 24f)) + Vector3.up * 1.7f;
                    yield return Tour(n + "_" + a, from, at + Vector3.up * 2f);
                }
                yield return Tour(n + "_street", ow.OnGround(at + new Vector3(2f, 0f, 14f)) + Vector3.up * 1.7f, at + new Vector3(-6f, 2f, -4f));
            }
        }
        Note("frame " + (Time.unscaledDeltaTime * 1000f).ToString("F1") + " ms at " + map);
    }
}
#endif
