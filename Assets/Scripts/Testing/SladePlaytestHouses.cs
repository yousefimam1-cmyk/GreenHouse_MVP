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
        // mosques, station, bank, cafe, sheds: each finished model once from its front, by day and at sunset
        foreach (float t in new[] { 0.34f, 0.655f })
        {
            c.ApplyRemote(c.Day, t, Weather.Sunny); string m = "pv_" + map + "_" + (t < 0.5f ? "day" : "set") + "_";
            foreach (string id in new[] { "QN1", "MN1", "QD1", "MD1", "QT1", "MT1", "ST1", "FBG", "FCG", "BS1", "BB1" })
            {
                Transform at = null; foreach (var x in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (x.name == "House/" + id) { at = x; break; }
                if (at == null) continue; if (t > 0.5f && id[0] != 'Q' && id[0] != 'S') continue;
                float far = id[0] == 'M' ? 17f : id == "QT1" ? 19f : id[0] == 'Q' ? 14f : id[0] == 'S' ? 13f : 8f; Vector3 p = at.position, f = at.forward, r = at.right;
                ow.StreamNow(p); yield return Game(2f); yield return Tour(m + id, ow.OnGround(p + f * far + r * far * 0.4f) + Vector3.up * 1.7f, p + Vector3.up * (id[0] == 'M' ? 8f : id[0] == 'F' ? 2.4f : 3.2f));
            }
        }
        foreach (var g in FindObjectsByType<LODGroup>(FindObjectsSortMode.None)) if (g.name.Contains("House/")) { Note("levels of " + g.name + ": " + g.lodCount); break; }
        Note("frame " + (Time.unscaledDeltaTime * 1000f).ToString("F1") + " ms at " + map);
    }

    /// <summary>Frame time at fixed spots of the yard, the village and the town (same spots on every version): middle of 9 drawn frames, with and without the sun's shadows.</summary>
    private IEnumerator HousePerf(string map)
    {
        var ow = OpenWorld.Instance; Need(ow != null && ow.IsBuilt, "the open world is not built"); var c = WorldClock.Instance; c.ApplyRemote(c.Day, 0.34f, Weather.Sunny); var yard = FarmYard.Instance;
        Vector3 v = ow.OnGround(ow.Layout.Poi(map == "najd" ? "old_village" : "village").pos), t = ow.OnGround(ow.Layout.Poi("town").pos);
        var spots = new[] { ("yard", yard.View, yard.LookAt), ("village_a", v + new Vector3(0f, 0f, 30f), v + new Vector3(0f, 2f, -20f)), ("village_b", v + new Vector3(0f, 0f, -24f), v + new Vector3(0f, 2f, 20f)), ("town_a", t + new Vector3(2f, 0f, 30f), t + new Vector3(-6f, 3f, 0f)), ("town_b", t + new Vector3(0f, 0f, -34f), t + new Vector3(0f, 3f, 20f)) };
        var tri = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Triangles Count"); var draws = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count");
        float all = 0f, bare = 0f; var sun = RenderSettings.sun;
        foreach (var s in spots)
        {
            ow.StreamNow(s.Item2); yield return Game(2f); yield return Tour("hp_" + map + "_" + s.Item1, ow.OnGround(s.Item2) + Vector3.up * 1.7f, s.Item3);
            Camera cam = tourCam, main = Camera.main; cam.enabled = true; if (main != null && main != cam) main.enabled = false; Pace(0.05f, 1); var was = sun != null ? sun.shadows : LightShadows.None; var ms = new float[2];
            for (int k = 0; k < 2; k++)
            {
                if (sun != null) sun.shadows = k == 0 ? was : LightShadows.None; for (int i = 0; i < 4; i++) yield return null;
                var l = new System.Collections.Generic.List<float>(); for (int i = 0; i < 9; i++) { float r0 = Time.realtimeSinceStartup; yield return null; l.Add((Time.realtimeSinceStartup - r0) * 1000f); } l.Sort(); ms[k] = l[4];
            }
            long counted = tri.LastValue, calls = draws.LastValue; if (sun != null) sun.shadows = was; all += ms[0]; bare += ms[1];
            int big = 0; long seen = 0; var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.isVisible && r.enabled) { var f = r.GetComponent<MeshFilter>(); if (f == null || f.sharedMesh == null || !GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue; long n = 0; for (int q = 0; q < f.sharedMesh.subMeshCount; q++) n += f.sharedMesh.GetIndexCount(q) / 3; seen += n; big++; }
            Note(s.Item1 + ": " + ms[0].ToString("F0") + " ms, without sun shadows " + ms[1].ToString("F0") + " ms; " + big + " renderers, " + seen / 1000 + "k triangles; counters " + counted / 1000 + "k, " + calls + " draws"); cam.enabled = false; if (main != null) main.enabled = true; Fast();
        }
        tri.Dispose(); draws.Dispose(); Note("PERF " + map + " mean " + (all / spots.Length).ToString("F0") + " ms, without sun shadows " + (bare / spots.Length).ToString("F0") + " ms");
        if (map != "najd") yield break;
        // what draws the pale rims in the shade: one thing off at a time at the first door
        foreach (var h in ow.Homes)
        {
            if (h.place != "old_village") continue; ow.StreamNow(h.door); yield return Game(2f); Vector3 f = Quaternion.Euler(0f, h.yaw, 0f) * Vector3.forward, r = new Vector3(f.z, 0f, -f.x), from = ow.OnGround(h.door + f * 4.2f + r * 2f) + Vector3.up * 1.7f, at = h.door - r * 0.8f + Vector3.up * 1.9f;
            var go = new GameObject("Rim probe"); var vol = go.AddComponent<UnityEngine.Rendering.Volume>(); vol.isGlobal = true; vol.priority = 3000f; var prof = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>(); vol.sharedProfile = prof;
            var cs = prof.Add<UnityEngine.Rendering.HighDefinition.ContactShadows>(true); cs.enable.Override(false); var sr = prof.Add<UnityEngine.Rendering.HighDefinition.ScreenSpaceReflection>(true); sr.enabled.Override(false); var ind = prof.Add<UnityEngine.Rendering.HighDefinition.IndirectLightingController>(true); ind.reflectionLightingMultiplier.Override(0f); ind.active = false; cs.active = sr.active = false;
            string[] names = { "as_is", "contact_off", "ssr_off", "reflection_0", "sun_off", "shadow_off" };
            for (int k = 0; k < names.Length; k++) { cs.active = k == 1; sr.active = k == 2; ind.active = k == 3; if (sun != null) { sun.enabled = k != 4; sun.shadows = k == 5 ? LightShadows.None : LightShadows.Soft; } yield return Game(0.5f); yield return Tour("rim_" + names[k], from, at); }
            if (sun != null) sun.enabled = true; Destroy(go); break;
        }
    }
}
#endif
