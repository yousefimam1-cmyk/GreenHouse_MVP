#if UNITY_5_3_OR_NEWER
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Scenarios "look8" / "look8_delta": the ground, plants, water, roads and vehicles at eye height, by day and
/// towards sunset, with the drawn frame time of every view (software GPU: compare runs only).</summary>
public partial class SladePlaytest
{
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
                if (p.kind != PoiKind.WadiDam && p.kind != PoiKind.Oasis && p.kind != PoiKind.OldVillage && p.kind != PoiKind.Barrage && p.kind != PoiKind.Ferry && p.kind != PoiKind.Ezba) continue;
                Vector3 a = ow.OnGround(p.arrival, 1.7f), c = ow.OnGround(p.pos, 1f); add(p.id, a, c);
                add(p.id + "_road", a, a + Vector3.ProjectOnPlane(a - c, Vector3.up).normalized * 12f + Vector3.down * 1.4f);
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
                if (v.Key != "yard" && v.Key != "ground") continue;
                // what each new thing costs, measured in the same run: all on, near ground off, 1K textures, all on again
                foreach (string part in new[] { "all", "nonear", "lowtex", "again" })
                {
                    NearGround.Off = part == "nonear"; if (part == "lowtex") { LookLibrary.SetHighRes(false); GroundLook.SetHighRes(false); }
                    tourCam.enabled = true; main.enabled = false; Pace(0.05f, 1); yield return Frames(30);
                    float p0 = Time.realtimeSinceStartup; yield return Frames(30); float pm = (Time.realtimeSinceStartup - p0) * 1000f / 30f;
                    tourCam.enabled = false; main.enabled = true; Fast(); NearGround.Off = false; Note("part " + v.Key + " " + part + " " + pm.ToString("F0") + " ms, " + NearGround.Drawn + " things");
                    if (part == "lowtex") { LookLibrary.SetHighRes(true); GroundLook.SetHighRes(true); }
                }
            }
        }
    }
}
#endif
