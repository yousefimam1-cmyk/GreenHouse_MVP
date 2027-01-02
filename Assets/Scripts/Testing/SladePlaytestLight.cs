#if UNITY_5_3_OR_NEWER
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// <summary>Scenarios "light" / "light_delta": six views per map at 7:00, noon, sunset and midnight with the old and the new
/// light, then what each part costs, measured in the same run (software GPU: compare only).</summary>
public partial class SladePlaytest
{
    private void OldLight(bool old) { PhysicalSky.Allowed = !old; HdrpLook.CloudShadows = !old; HdrpLook.Instance.MarkDirty(); }

    private IEnumerator LightView(string name, Vector3 from, Vector3 at, int settle)
    {
        var hud = new List<Canvas>(); foreach (var cv in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) if (cv.enabled && cv.isRootCanvas && cv.renderMode != RenderMode.WorldSpace) { cv.enabled = false; hud.Add(cv); }
        TourOn(from, at); yield return Frames(settle); yield return RawShot(name); TourOff(); foreach (var cv in hud) if (cv != null) cv.enabled = true;
        Note(name + ": " + SunLine() + " amb " + Amb() + " brightness " + lastBrightness.ToString("F0"));
    }
    private Camera lightMain;
    private void TourOn(Vector3 from, Vector3 at)
    {
        Pace(0.05f, 1); lightMain = Camera.main;
        float g; if (TerrainHeight(from, out g) && from.y < g + 1.5f) from.y = g + 1.5f;
        tourCam.transform.position = from; tourCam.transform.rotation = Quaternion.LookRotation(at - from); tourCam.enabled = true; if (lightMain != null) lightMain.enabled = false;
    }
    private void TourOff() { tourCam.enabled = false; if (lightMain != null) lightMain.enabled = true; Fast(); }

    private IEnumerator LightBody()
    {
        var ow = OpenWorld.Instance; var clock = WorldClock.Instance; Vector3 farm = FarmFields.Instance.GridCenter;
        var views = new List<KeyValuePair<string, Vector3[]>>();
        System.Action<string, Vector3, Vector3> add = (n, from, at) => views.Add(new KeyValuePair<string, Vector3[]>(n, new[] { from, at }));
        add("yard", farm + new Vector3(-16f, 1.7f, -16f), farm); add("sun", farm + new Vector3(-20f, 1.7f, 8f), Vector3.zero);
        if (FarmTruck.Instance != null) { var v = FarmTruck.Instance.transform; add("truck", v.position + v.forward * 4.5f + v.right * 3f + Vector3.up * 1.7f, v.position + Vector3.up); }
        foreach (var k in new[] { PoiKind.WadiDam, PoiKind.Oasis, PoiKind.OldVillage, PoiKind.Ferry, PoiKind.Barrage, PoiKind.Ezba })
            foreach (var p in ow.Layout.Pois) if (p.kind == k && views.Count < 6) { add(p.id, ow.OnGround(p.arrival, 1.7f), ow.OnGround(p.pos, 1.5f)); break; }
        if (views.Count > 3)
        {   // water: the middle of the Nile at the barrage, and a canal bank
            bool nile = ow.Layout.Poi("n_hassan") != null; Vector3 mid = ow.Layout.Center + new Vector3(-1652f, 0f, 200f);
            if (nile) { views[2] = new KeyValuePair<string, Vector3[]>("nile", new[] { mid + new Vector3(60f, 6f, -90f), mid }); views[3] = new KeyValuePair<string, Vector3[]>("nile_low", new[] { mid + new Vector3(6f, 1.5f, -34f), mid + new Vector3(-60f, 0f, 30f) }); }
            else foreach (var p in ow.Layout.Pois) if (p.kind == PoiKind.OldVillage) { Vector3 f = (p.pos - p.arrival).normalized; add("street", ow.OnGround(p.pos - f * 6f, 1.7f), ow.OnGround(p.pos + f * 20f, 2f)); break; }
        }
        foreach (var p in ow.Layout.Pois)
        {   // inside a village: along its street, and a house front with its tree
            if (p.kind != PoiKind.OldVillage && p.kind != PoiKind.Ezba) continue; Vector3 f = (p.pos - p.arrival).normalized, side = Vector3.Cross(Vector3.up, f);
            add("village", ow.OnGround(p.pos - f * 14f, 1.7f), ow.OnGround(p.pos + f * 10f, 2.5f)); add("village_side", ow.OnGround(p.pos + f * 12f - side * 9f, 1.7f), ow.OnGround(p.pos - f * 2f + side * 8f, 2.5f)); break;
        }
        {   // plants against the light
            Vector3 b = farm; float best = 1e9f; foreach (var t in TreeMark.All) { if (t == null || (t.species ?? "").Contains("Palm")) continue; float d = (t.transform.position - farm).sqrMagnitude; if (d < best) { best = d; b = t.transform.position; } }
            add("leaves", b + new Vector3(4.5f, 1.7f, 3f), b + Vector3.up * 3.6f);
        }
        yield return Tour("warm", views[0].Value[0], views[0].Value[1]);
        string[] tags = { "0700", "noon", "sunset", "night" }; float[] hours = { 0.0417f, 0.25f, 0.483f, 0.75f };
        foreach (var v in views)
        {
            yield return Teleport(ow.OnGround(v.Value[0]), 0.3f, v.Key); step.helped = false;
            for (int old = 0; old >= 0; old--)
            {
                OldLight(old == 1);
                for (int h = 0; h < 4; h++)
                {
                    clock.ApplyRemote(clock.Day, hours[h], Weather.Sunny); yield return Game(1f); Vector3 at = v.Value[1];
                    if (v.Key == "leaves") { Vector3 s0 = -RenderSettings.sun.transform.forward; s0.y = 0f; s0 = s0.normalized; Vector3 c0 = new Vector3(v.Value[1].x, v.Value[0].y, v.Value[1].z); v.Value[0] = c0 - s0 * 6f; }
                    if (v.Key == "sun") { Vector3 to = -RenderSettings.sun.transform.forward; to.y = 0f; at = v.Value[0] + to.normalized * 20f + Vector3.up * (h == 1 ? 1f : 2.5f); }
                    if (h == 3 && old == 0) { TourOn(v.Value[0], at); yield return Frames(6); TourOff(); }
                    yield return LightView(tags[h] + "_" + v.Key + (old == 1 ? "_old" : "_new"), v.Value[0], at, 14);
                }
            }
        }
        yield return LightExtra(views, hours);
        // cost of every part at noon in the yard
        clock.ApplyRemote(clock.Day, 0.25f, Weather.Sunny); yield return Teleport(ow.OnGround(views[0].Value[0]), 0.3f, "the yard"); OldLight(false);
        foreach (string part in new[] { "warm_up", "drawer_on", "drawer_off", "drawer_on_again", "drawer_off_again" })
        {
            var asset = GraphicsSettings.currentRenderPipeline as HDRenderPipelineAsset; if (asset != null) asset.gpuResidentDrawerMode = part.StartsWith("drawer_off") ? GPUResidentDrawerMode.Disabled : GPUResidentDrawerMode.InstancedDrawing;
            PhysicalSky.Allowed = part != "no_sky" && !part.StartsWith("old"); HdrpLook.CloudShadows = part != "no_cloud_shadow" && !part.StartsWith("old"); HdrpLook.Instance.MarkDirty();
            TourOn(views[0].Value[0], views[0].Value[1]); yield return Frames(20); ResetCounters(); float p0 = Time.realtimeSinceStartup; yield return Frames(30);
            float ms = (Time.realtimeSinceStartup - p0) * 1000f / 30f; TourOff(); Note("part " + part + " " + ms.ToString("F0") + " ms, cpu " + Counters());
        }
        OldLight(false);
    }

    private readonly Dictionary<string, Unity.Profiling.ProfilerRecorder> recorders = new Dictionary<string, Unity.Profiling.ProfilerRecorder>();
    private static readonly string[] counterNames = { "Draw Calls Count", "SetPass Calls Count", "CPU Render Thread Frame Time", "CPU Main Thread Frame Time" };
    private void ResetCounters()
    {
        foreach (var n in counterNames) { if (recorders.ContainsKey(n)) recorders[n].Dispose(); recorders[n] = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, n, 30); }
    }
    private string Counters()
    {
        var b = new System.Text.StringBuilder();
        foreach (var n in counterNames) { var r = recorders[n]; double sum = 0; for (int k = 0; k < r.Count; k++) sum += r.GetSample(k).Value; b.Append(n + " " + (r.Valid && r.Count > 0 ? (sum / r.Count).ToString("F0") : "-") + ", "); }
        return b.ToString();
    }

    /// <summary>One view with one thing changed each (tuning), a face, rain, a dust storm.</summary>
    private IEnumerator LightExtra(List<KeyValuePair<string, Vector3[]>> views, float[] hours)
    {
        var ow = OpenWorld.Instance; var clock = WorldClock.Instance; var a = views[0].Value; yield return Teleport(ow.OnGround(a[0]), 0.3f, "the yard");
        clock.ApplyRemote(clock.Day, 0.2f, Weather.Sunny); yield return Game(1f);
        PersonBody face = null; float best = 1e9f; foreach (var b in FindObjectsByType<PersonBody>(FindObjectsSortMode.None)) { float d = (b.transform.position - a[0]).sqrMagnitude; if (d < best) { best = d; face = b; } }
        if (face != null) { Transform f = face.transform; yield return Teleport(ow.OnGround(f.position + f.forward * 4f), 0.3f, "a face"); yield return LightView("x_face", f.position + f.forward * 1.1f + f.right * 0.35f + Vector3.up * 1.62f, f.position + Vector3.up * 1.58f, 14); }
        yield return Teleport(ow.OnGround(a[0]), 0.3f, "the yard");
        foreach (var w in new[] { Weather.Rain, Weather.Cloudy }) { clock.ApplyRemote(clock.Day, 0.2f, w); yield return Game(12f); yield return LightView("x_" + w, a[0], a[1], 14); }
        clock.ApplyRemote(clock.Day, 0.2f, Weather.Sunny); yield return Game(10f); string storm = null; foreach (var e in EventDirector.Instance.AllEvents) if (e.type == "haboob") storm = e.id;
        if (storm != null && EventDirector.Instance.StartNow(storm)) { if (CutsceneDirector.Busy) yield return Film("sandstorm"); yield return Game(8f); yield return LightView("x_storm", a[0], a[1], 14); EventDirector.Instance.EndActive(); yield return Game(3f); }
    }
}
#endif
