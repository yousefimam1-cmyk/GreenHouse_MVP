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
            // the finished houses from 4 m and 15 m in front of the door, neighbours of the village one after the other
            int seen = 0; string vid = village != null ? village.id : "";
            foreach (var h in ow.Homes)
            {
                if (h.place != vid || seen >= 6) continue; Vector3 f = Quaternion.Euler(0f, h.yaw, 0f) * Vector3.forward, r = new Vector3(f.z, 0f, -f.x); if (seen == 0) { ow.StreamNow(h.door); yield return Game(2f); }
                yield return Tour(m + "front_" + seen, ow.OnGround(h.door + f * 4.2f + r * 2f) + Vector3.up * 1.7f, h.door - r * 0.8f + Vector3.up * 1.9f);
                if (seen < 2) yield return Tour(m + "front_" + seen + "_far", ow.OnGround(h.door + f * 7f + r * 9f) + Vector3.up * 1.7f, h.door - f * 3f + Vector3.up * 2.4f);
                if (seen == 0 && t < 0.5f)
                {   // the same picture without screen-space shading: is a pale rim round things ours or the renderer's?
                    var go = new GameObject("No AO"); var vol = go.AddComponent<UnityEngine.Rendering.Volume>(); vol.isGlobal = true; vol.priority = 3000f; var prof = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>(); vol.sharedProfile = prof;
                    var ao = prof.Add<UnityEngine.Rendering.HighDefinition.ScreenSpaceAmbientOcclusion>(true); ao.intensity.Override(0f);
                    yield return Tour(m + "front_0_noao", ow.OnGround(h.door + f * 4.2f + r * 2f) + Vector3.up * 1.7f, h.door - r * 0.8f + Vector3.up * 1.9f); Destroy(go);
                }
                seen++;
            }
            if (town != null)
            {
                Vector3 at = ow.OnGround(town.pos); ow.StreamNow(at); yield return Game(2.5f);
                Vector3[] from = { new Vector3(2f, 0f, 30f), new Vector3(0f, 0f, -16f), new Vector3(3f, 0f, -24f) }, to = { new Vector3(-6f, 3f, 0f), new Vector3(20f, 2f, -30f), new Vector3(-16f, 3f, -17f) };
                for (int a = 0; a < from.Length; a++) yield return Tour(m + "town_" + a, ow.OnGround(at + from[a]) + Vector3.up * 1.7f, at + to[a]);
            }
            if (ow.Town != null && ow.Town.plan != null)
            {   // street fronts of the town, across the pavement
                int shops = 0, homes = 0; var root = ow.Town.root;
                foreach (var l in ow.Town.plan.lots)
                {
                    bool shop = l.use == WorldTown.Use.Shop || l.use == WorldTown.Use.GeneralStore; if (!shop && l.use != WorldTown.Use.House) continue; if (shop ? shops >= 3 : homes >= 2) continue;
                    yield return Tour(m + (shop ? "shop_" + shops : "townhouse_" + homes), root.TransformPoint(l.P(3f, 0f, l.d * 0.5f + 6.5f)) + Vector3.up * 1.7f, root.TransformPoint(l.P(-0.5f, 2.3f, l.d * 0.5f))); if (shop) shops++; else homes++;
                }
            }
        }
        foreach (var g in FindObjectsByType<LODGroup>(FindObjectsSortMode.None)) if (g.name.Contains("House/")) { Note("levels of " + g.name + ": " + g.lodCount); break; }
        Note("frame " + (Time.unscaledDeltaTime * 1000f).ToString("F1") + " ms at " + map);
    }
}
#endif
