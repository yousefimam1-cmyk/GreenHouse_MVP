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
    private void OldLight(bool old) { PhysicalSky.Allowed = !old; HdrpLook.BounceAllowed = !old; HdrpLook.CloudShadows = !old; HdrpLook.Instance.MarkDirty(); }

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
        yield return Tour("warm", views[0].Value[0], views[0].Value[1]);
        string[] tags = { "0700", "noon", "sunset", "night" }; float[] hours = { 0.0417f, 0.25f, 0.483f, 0.75f };
        foreach (var v in views)
        {
            yield return Teleport(ow.OnGround(v.Value[0]), 0.3f, v.Key); step.helped = false;
            for (int old = 1; old >= 0; old--)
            {
                OldLight(old == 1);
                for (int h = 0; h < 4; h++)
                {
                    clock.ApplyRemote(clock.Day, hours[h], Weather.Sunny); yield return Game(1f); Vector3 at = v.Value[1];
                    if (v.Key == "sun") { Vector3 to = -RenderSettings.sun.transform.forward; to.y = 0f; at = v.Value[0] + to.normalized * 20f + Vector3.up * (h == 1 ? 1f : 2.5f); }
                    if (h == 3 && old == 0) { TourOn(v.Value[0], at); yield return Frames(6); TourOff(); }
                    yield return LightView(tags[h] + "_" + v.Key + (old == 1 ? "_old" : "_new"), v.Value[0], at, 14);
                }
            }
        }
        yield return LightExtra(views, hours);
        // cost of every part at noon in the yard
        clock.ApplyRemote(clock.Day, 0.25f, Weather.Sunny); yield return Teleport(ow.OnGround(views[0].Value[0]), 0.3f, "the yard"); OldLight(false);
        var asset = GraphicsSettings.currentRenderPipeline as HDRenderPipelineAsset;
        foreach (string part in new[] { "warm_up", "all", "old", "bounce", "no_cloud_shadow", "no_sky", "again", "drawer", "drawer_again" })
        {
            bool drawer = part.StartsWith("drawer"); HdrpLook.BounceFrom = part == "bounce" ? 0 : 3;
            if (asset != null && drawer) { asset.gpuResidentDrawerMode = GPUResidentDrawerMode.InstancedDrawing; }
            PhysicalSky.Allowed = part != "no_sky" && part != "old"; HdrpLook.BounceAllowed = part != "no_bounce" && part != "old"; HdrpLook.CloudShadows = part != "no_cloud_shadow" && part != "old"; HdrpLook.Instance.MarkDirty();
            TourOn(views[0].Value[0], views[0].Value[1]); yield return Frames(20); float p0 = Time.realtimeSinceStartup; yield return Frames(30);
            float ms = (Time.realtimeSinceStartup - p0) * 1000f / 30f; TourOff(); Note("part " + part + " " + ms.ToString("F0") + " ms, cpu " + Counters());
        }
        foreach (var v in views) { yield return Teleport(ow.OnGround(v.Value[0]), 0.3f, v.Key); yield return LightView("drawer_" + v.Key, v.Value[0], v.Value[1], 14); }
        if (asset != null) asset.gpuResidentDrawerMode = GPUResidentDrawerMode.Disabled;
        OldLight(false);
    }

    private readonly Dictionary<string, Unity.Profiling.ProfilerRecorder> recorders = new Dictionary<string, Unity.Profiling.ProfilerRecorder>();
    private string Counters()
    {
        var b = new System.Text.StringBuilder();
        foreach (var n in new[] { "Draw Calls Count", "Batches Count", "SetPass Calls Count", "CPU Render Thread Frame Time", "CPU Main Thread Frame Time" })
        { if (!recorders.ContainsKey(n)) recorders[n] = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, n); var r = recorders[n]; b.Append(n + " " + (r.Valid ? r.LastValue.ToString() : "-") + ", "); }
        return b.ToString();
    }

    /// <summary>One view with one thing changed each (tuning), a face, rain, a dust storm.</summary>
    private IEnumerator LightExtra(List<KeyValuePair<string, Vector3[]>> views, float[] hours)
    {
        var ow = OpenWorld.Instance; var clock = WorldClock.Instance; var a = views[0].Value; yield return Teleport(ow.OnGround(a[0]), 0.3f, "the yard");
        var go = new GameObject("Light AB"); var vol = go.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 3000f; vol.weight = 1f; var prof = ScriptableObject.CreateInstance<VolumeProfile>(); vol.sharedProfile = prof;
        var tm = prof.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES); tm.active = false;
        foreach (int h in new[] { 1, 2 })
        {
            clock.ApplyRemote(clock.Day, hours[h], Weather.Sunny); yield return Game(1f); string t = h == 1 ? "x_noon_" : "x_sunset_";
            HdrpLook.BounceFrom = 0; HdrpLook.Instance.MarkDirty(); yield return LightView(t + "bounce", a[0], a[1], 45); HdrpLook.BounceFrom = 3; HdrpLook.Instance.MarkDirty();
            var last = views[views.Count - 1]; yield return Teleport(ow.OnGround(last.Value[0]), 0.3f, last.Key);
            yield return LightView(t + "close_plain", last.Value[0], last.Value[1], 14); HdrpLook.BounceFrom = 0; HdrpLook.Instance.MarkDirty(); yield return LightView(t + "close_bounce", last.Value[0], last.Value[1], 45); HdrpLook.BounceFrom = 3; HdrpLook.Instance.MarkDirty();
            yield return Teleport(ow.OnGround(a[0]), 0.3f, "the yard"); tm.active = true; yield return LightView(t + "aces", a[0], a[1], 12); tm.active = false;
            float s = PhysicalSky.SkyGain; PhysicalSky.SkyGain = 2.8f; yield return Game(1f); yield return LightView(t + "sky_bright", a[0], a[1], 14); PhysicalSky.SkyGain = s;
        }
        Destroy(go); clock.ApplyRemote(clock.Day, 0.2f, Weather.Sunny); yield return Game(1f);
        PersonBody face = null; float best = 1e9f; foreach (var b in FindObjectsByType<PersonBody>(FindObjectsSortMode.None)) { float d = (b.transform.position - a[0]).sqrMagnitude; if (d < best) { best = d; face = b; } }
        if (face != null) { Transform f = face.transform; yield return Teleport(ow.OnGround(f.position + f.forward * 4f), 0.3f, "a face"); yield return LightView("x_face", f.position + f.forward * 1.1f + f.right * 0.35f + Vector3.up * 1.62f, f.position + Vector3.up * 1.58f, 14); }
        yield return Teleport(ow.OnGround(a[0]), 0.3f, "the yard");
        foreach (var w in new[] { Weather.Rain, Weather.Cloudy }) { clock.ApplyRemote(clock.Day, 0.2f, w); yield return Game(12f); yield return LightView("x_" + w, a[0], a[1], 14); }
        clock.ApplyRemote(clock.Day, 0.2f, Weather.Sunny); yield return Game(10f); string storm = null; foreach (var e in EventDirector.Instance.AllEvents) if (e.type == "haboob") storm = e.id;
        if (storm != null && EventDirector.Instance.StartNow(storm)) { if (CutsceneDirector.Busy) yield return Film("sandstorm"); yield return Game(8f); yield return LightView("x_storm", a[0], a[1], 14); EventDirector.Instance.EndActive(); yield return Game(3f); }
    }
}
#endif
