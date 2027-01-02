#if UNITY_5_3_OR_NEWER
using System.Collections;
using UnityEngine;

/// <summary>Pictures of the buildings at eye height, by day and at sunset: the farm house, the yard gate, the village street, the town (scenario "houses").</summary>
public partial class SladePlaytest
{
    private IEnumerator HouseViews(string map)
    {
        var ow = OpenWorld.Instance; Need(ow != null && ow.IsBuilt, "the open world is not built"); var c = WorldClock.Instance;
        var yard = FarmYard.Instance; var village = ow.Layout.Poi(map == "najd" ? "old_village" : "village"); var town = ow.Layout.Poi("town");
        foreach (float t in new[] { 0.34f, 0.655f })
        {
            c.ApplyRemote(c.Day, t, Weather.Sunny); string m = "hv_" + map + "_" + (t < 0.5f ? "day" : "set") + "_";
            if (yard != null)
            {
                ow.StreamNow(yard.transform.position); yield return Game(2f);
                yield return Tour(m + "farmhouse", yard.View + Vector3.up * 1.7f, yard.LookAt);
                yield return Tour(m + "farmhouse_near", yard.transform.TransformPoint(new Vector3(4f, 1.7f, 7f)), yard.HousePosition + Vector3.up * 1.6f);
                Vector3 g = new Vector3(3f, 1.7f, FarmPlan.GateZ + 13f); yield return Tour(m + "gate", g, new Vector3(-3f, 2f, FarmPlan.GateZ - 4f));
            }
            if (village != null)
            {
                Vector3 at = ow.OnGround(village.pos); ow.StreamNow(at); yield return Game(2.5f);
                // along its street, across it and close to a front
                Vector3[] from = { new Vector3(1.5f, 0f, 26f), new Vector3(-2f, 0f, -20f), new Vector3(3f, 0f, 14f), new Vector3(-24f, 0f, 20f) }, to = { new Vector3(-3f, 2f, 0f), new Vector3(4f, 2f, 6f), new Vector3(-9f, 2f, 18f), new Vector3(0f, 2f, 0f) };
                for (int a = 0; a < from.Length; a++) yield return Tour(m + "village_" + a, ow.OnGround(at + from[a]) + Vector3.up * 1.7f, at + to[a]);
            }
            if (town != null)
            {
                Vector3 at = ow.OnGround(town.pos); ow.StreamNow(at); yield return Game(2.5f);
                Vector3[] from = { new Vector3(2f, 0f, 30f), new Vector3(0f, 0f, -16f), new Vector3(3f, 0f, -24f) }, to = { new Vector3(-6f, 3f, 0f), new Vector3(20f, 2f, -30f), new Vector3(-16f, 3f, -17f) };
                for (int a = 0; a < from.Length; a++) yield return Tour(m + "town_" + a, ow.OnGround(at + from[a]) + Vector3.up * 1.7f, at + to[a]);
            }
        }
        Note("frame " + (Time.unscaledDeltaTime * 1000f).ToString("F1") + " ms at " + map);
    }
}
#endif
