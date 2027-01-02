#if UNITY_5_3_OR_NEWER
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Scenarios "look8" / "look8_delta": the ground, plants, water, roads and vehicles at eye height, by day and
/// towards sunset, with the drawn frame time of every view (software GPU: compare runs only).</summary>
public partial class SladePlaytest
{
    private static Vector3 GridCenter0() { var f = FarmFields.Instance; return f.GridCenter + f.GridRotation * new Vector3(-7f, 0f, 0f); }

    private IEnumerator Look8Body()
    {
        var ow = OpenWorld.Instance; var clock = WorldClock.Instance; Vector3 farm = FarmFields.Instance.GridCenter;
        var views = new List<KeyValuePair<string, Vector3[]>>();
        System.Action<string, Vector3, Vector3> add = (n, from, at) => views.Add(new KeyValuePair<string, Vector3[]>(n, new[] { from, at }));
        add("yard", farm + new Vector3(-16f, 1.7f, -16f), farm);
        add("rows", farm + new Vector3(-3f, 1.6f, -4f), farm + new Vector3(2f, 0f, 3f));
        add("ground", farm + new Vector3(-20f, 1.7f, -8f), farm + new Vector3(-18f, 0f, -6f));
        TreeMark near = null, palm = null; float dn = float.MaxValue, dp = float.MaxValue;
        foreach (var t in TreeMark.All)
        {
            if (t == null) continue; float d = (t.transform.position - farm).sqrMagnitude; bool isPalm = (t.species ?? "").Contains("Palm");
            if (isPalm ? d < dp : d < dn) { if (isPalm) { palm = t; dp = d; } else { near = t; dn = d; } }
        }
        if (near != null) add("tree", near.transform.position + new Vector3(-5f, 1.7f, -5f), near.transform.position + Vector3.up * 2.2f);
        if (palm != null) add("palm", palm.transform.position + new Vector3(-6f, 1.7f, -6f), palm.transform.position + Vector3.up * 4f);
        if (FarmTruck.Instance != null) { var v = FarmTruck.Instance.transform; add("truck", v.position + v.forward * 4.5f + v.right * 3f + Vector3.up * 1.7f, v.position + Vector3.up); }
        if (ow != null && ow.IsBuilt)
            foreach (var p in ow.Layout.Pois)
            {
                if (p.kind != PoiKind.WadiDam && p.kind != PoiKind.Oasis && p.kind != PoiKind.OldVillage && p.kind != PoiKind.Marqab && p.kind != PoiKind.RedDunes && p.kind != PoiKind.Barrage && p.kind != PoiKind.Ferry && p.kind != PoiKind.Ezba) continue;
                Vector3 a = ow.OnGround(p.arrival, 1.7f), c = ow.OnGround(p.pos, 1f); add(p.id, a, c);
                add(p.id + "_road", a, a + Vector3.ProjectOnPlane(a - c, Vector3.up).normalized * 12f + Vector3.down * 1.4f);
            }
        var fs = FarmFields.Instance.Fields;
        if (fs.Count > 0) { var c0 = Build.OnGround(GridCenter0()); add("field", c0 + new Vector3(-7f, 1.6f, -9f), c0); }
        if (ow != null && ow.IsBuilt && !ow.Layout.Delta)
        {   // the foot of the west cliff and the back of a red dune
            bool cliff = false, dune = false;
            for (float x = -900f; x > -1950f && !cliff; x -= 6f) { var p = ow.OnGround(ow.Layout.Center + new Vector3(x, 0f, 100f)); if (ow.GroundY(p + Vector3.left * 6f) - p.y > 7f) { add("cliff", p + new Vector3(30f, 2f, 0f), p + new Vector3(-12f, 14f, 6f)); cliff = true; } }
            for (float z = -900f; z > -1900f && !dune; z -= 20f) for (float x = -600f; x < 900f && !dune; x += 40f) { var p = ow.OnGround(ow.Layout.Center + new Vector3(x, 0f, z)); if (ow.Shape.RedSands(p.x, p.z) > 0.8f) { add("dune", p + Vector3.up * 1.7f, ow.OnGround(p + new Vector3(4f, 0f, 5f))); dune = true; } }
        }
        foreach (float h in new[] { 0.25f, 0.46f })
        {
            clock.ApplyRemote(clock.Day, h, Weather.Sunny); yield return Game(3f); string tag = h < 0.3f ? "day_" : "sunset_";
            foreach (var v in views)
            {
                if (Body != null) yield return Teleport(ow != null && ow.IsBuilt ? ow.OnGround(v.Value[0]) : v.Value[0], 0.3f, v.Key); step.helped = false;   // so grass, detail and sound follow
                yield return Tour(tag + v.Key, v.Value[0], v.Value[1]);
                if (h > 0.3f) continue;
                var main = Camera.main; tourCam.enabled = true; main.enabled = false; Pace(0.05f, 1); yield return Frames(3);
                float r0 = Time.realtimeSinceStartup; yield return Frames(10); float ms = (Time.realtimeSinceStartup - r0) * 100f;
                tourCam.enabled = false; main.enabled = true; Fast(); Note("frame " + v.Key + " " + ms.ToString("F0") + " ms");
            }
        }
        // the same yard and road as a phone draws them (Low preset): the ground must not turn orange
        int was = GraphicsEnhancer.Preset; GraphicsEnhancer.SetPreset(GraphicsEnhancer.PresetLow); clock.ApplyRemote(clock.Day, 0.25f, Weather.Sunny); yield return Game(3f);
        foreach (var v in views) if (v.Key == "yard" || v.Key == "ground") yield return Tour("phone_" + v.Key, v.Value[0], v.Value[1]);
        GraphicsEnhancer.SetPreset(was);
    }
}
#endif
