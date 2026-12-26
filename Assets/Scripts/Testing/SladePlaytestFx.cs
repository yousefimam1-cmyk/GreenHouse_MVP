#if UNITY_5_3_OR_NEWER
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// <summary>Weather and effects from close by (fx, fx_delta) and the hunt for single black pictures (fx_black).</summary>
public partial class SladePlaytest
{
    private static float Middle(Texture2D t)
    {
        float s = 0f; for (int y = 0; y < 12; y++) for (int x = 0; x < 16; x++) { var c = t.GetPixel((int)(t.width * (0.3f + 0.4f * x / 16f)), (int)(t.height * (0.25f + 0.5f * y / 12f))); s += (c.r + c.g + c.b) / 3f; }
        return s / 192f * 255f;
    }

    private bool cycleWalk, mapBefore; private readonly List<int> badFrames = new List<int>();
    /// <summary>Pictures right after a pause in drawing (that is when the black ones came), with parts switched off in turn.</summary>
    private IEnumerator FxBlackBody()
    {
        var names = new[] { "stop NaN off", "stop NaN on (as shipped)" };
        var black = new int[names.Length]; var white = new int[names.Length]; var seen = new int[names.Length];
        var cam = Camera.main; var hd = cam.GetComponent<HDAdditionalCameraData>(); var fx = WeatherFX.Instance;
        var water = new List<Renderer>(); foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name == "Mazraa/Water") water.Add(r);
        Note(water.Count + " water renderers, stop NaN is " + hd.stopNaNs + ", antialiasing " + hd.antialiasing + ", preset " + GraphicsEnhancer.Preset);
        float shift = 0f; foreach (char ch in scenario) shift += ch * 11f;   // fx_black_a, _b ...: other directions on every machine
        var spy = NanSpy.Install(this);
        float t0 = Time.realtimeSinceStartup;
        for (int cycle = 0; Time.realtimeSinceStartup - t0 < 1150f; cycle++)
        {
            int k = cycle % names.Length;
            Fast(); hd.stopNaNs = k == 1; cycleWalk = cycle % 4 < 2; fx.gameObject.SetActive(true);
            Vector3 look = Body.position + Quaternion.Euler(0f, (cycle * 37f + shift), 0f) * new Vector3(0f, 1.2f, 12f); yield return Aim(() => look, 3f, 20); yield return Frames(20);
            Pace(1f / 60f, 1);
            Hold(Key.W, cycleWalk);   // half of the cycles walk: footstep dust, bobbing camera
            for (int f = 0; f < 14; f++)
            {
                bool map = Minimap.Instance != null && Minimap.Instance.MapCamera != null && Minimap.Instance.MapCamera.enabled;
                spy.label = names[k] + ", cycle " + cycle + " frame " + f;
                yield return new WaitForEndOfFrame();
                var t = ScreenCapture.CaptureScreenshotAsTexture(); float m = Middle(t); seen[k]++;
                if (m < 5f || m > 250f)
                {
                    if (m < 5f) black[k]++; else white[k]++; badFrames.Add(Time.frameCount);
                    Note((m < 5f ? "BLACK" : "WHITE") + " picture: cycle " + cycle + " (" + names[k] + "), frame " + f + " after the pause, minimap drawn now " + map + ", one before " + mapBefore + ", ambient " + RenderSettings.ambientProbe[0, 0].ToString("F3") + ", exposure " + (HdrpLook.Instance != null ? HdrpLook.Instance.AppliedExposureEV.ToString("F2") : "?") + " EV, haze " + fx.Model.Haze.ToString("F2") + ", motes " + MazraaFx.Live(FxKind.Mote) + ", dust " + MazraaFx.Live(FxKind.Dust));
                    if (black[k] + white[k] <= 2) System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "bad_" + k + "_" + cycle + "_" + f + ".jpg"), t.EncodeToJPG(80));
                }
                Destroy(t); mapBefore = map;
            }
            Hold(Key.W, false);
        }
        Fast(); if (Minimap.Instance != null) Minimap.Instance.enabled = true;
        yield return Frames(60); foreach (int bf in badFrames) for (int q = bf - 2; q <= bf + 1; q++) Note("brightness inside HDRP, frame " + q + (q == bf ? " (the black one)" : "") + ": before transparent " + NanSpy.At(q, false) + ", before post " + NanSpy.At(q, true));
        Note("broken pixels before post-processing: " + spy.report + "; before the transparent things: " + NanSpy.Opaque()); NanSpy.Remove(); hd.stopNaNs = true;
        for (int k = 0; k < names.Length; k++) Note(names[k] + ": " + black[k] + " black, " + white[k] + " white of " + seen[k]);
    }

    private IEnumerator FxLook(Vector3 from, Vector3 at, string name, float wait = 2f)
    {
        Put(from); yield return Frames(4); yield return Aim(() => at, 1.5f, 60); yield return Game(wait); yield return Shot(name, 8);
    }
    private void Put(Vector3 p)
    {
        var cc = Body.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false;
        Body.position = Build.OnGround(p, 0.1f); if (cc != null) cc.enabled = true; Physics.SyncTransforms();
    }

    private IEnumerator FxBody()
    {
        var c = WorldClock.Instance; var fx = WeatherFX.Instance; Fast(); Vector3 start = Body.position;
        // fires at dusk and at night
        FxSource fire = null; foreach (var s in FxSource.All) if (s != null && s.kind == FxSourceKind.CampFire && (fire == null || (s.Point - start).sqrMagnitude < (fire.Point - start).sqrMagnitude)) fire = s;
        Need(fire != null, "no camp fire on the farm");
        c.ApplyRemote(c.Day, 0.52f, Weather.Sunny); yield return Game(2f);
        yield return FxLook(fire.Point + new Vector3(2.2f, 0f, 1.4f), fire.Point + Vector3.up * 0.4f, "fire_dusk", 4f);
        Note("fire: burning " + fire.Burning + ", lit sources " + FarmFx.Instance.LitSources + ", flames so far " + MazraaFx.Emitted(FxKind.Fire) + ", embers " + MazraaFx.Emitted(FxKind.Ember)); Expect(fire.Burning, "the camp fire does not burn at 18:30");
        c.ApplyRemote(c.Day, 0.72f, Weather.Sunny); yield return Game(4f); yield return FxLook(fire.Point + new Vector3(-4.5f, 0f, 3f), fire.Point + Vector3.up * 0.6f, "fire_night", 4f);
        // stars
        Vector3 up = Body.position + new Vector3(0f, 14f, 16f); yield return Aim(() => up, 2f, 60); yield return Shot("stars", 8);
        foreach (Transform t in fx.transform) if (t.name == "Stars")
        { var r = t.GetComponent<MeshRenderer>(); var mf = t.GetComponent<MeshFilter>(); Note("stars: value " + fx.Model.Stars.ToString("F2") + ", active " + t.gameObject.activeSelf + ", visible " + r.isVisible + ", shader " + r.sharedMaterial.shader.name + ", queue " + r.sharedMaterial.renderQueue + ", shape " + r.sharedMaterial.GetFloat("_Shape") + ", vertices " + mf.sharedMesh.vertexCount + ", colours " + mf.sharedMesh.colors.Length + ", scale " + t.localScale.x + ", far " + Camera.main.farClipPlane); }
        // rain: soaked ground and puddles
        c.ApplyRemote(c.Day, 0.3f, Weather.Rain); Put(start); yield return Game(100f); Vector3 low = start + new Vector3(0f, 0f, 6f); yield return Aim(() => low, 2f, 60); yield return Shot("rain_puddles", 8); Note("puddles: " + fx.PuddleCount + ", drops " + MazraaFx.Live(FxKind.Rain) + ", under a roof here: " + WeatherFX.UnderRoof(Camera.main.transform.position));
        c.ApplyRemote(c.Day, 0.3f, Weather.Sunny); yield return Game(12f); yield return Shot("puddles_after", 8);
        // storm: wall, inside, what is left
        string storm = null; foreach (var e in EventDirector.Instance.AllEvents) if (e.type == "haboob") storm = e.id; EventDirector.Instance.StartNow(storm); yield return Film("sandstorm");
        Vector3 wind = start + new Vector3(0.6f, 0.25f, 0.8f) * 60f; yield return Aim(() => wind, 2f, 60);
        foreach (float t in new[] { 4f, 10f, 12f, 25f }) { yield return Game(t); yield return Shot("haboob_" + t, 8); Note("storm " + EventDirector.Instance.StormProgress.ToString("F2") + ": dust " + fx.Model.StormDust.ToString("F2") + ", sheltered " + fx.Sheltered + ", hint " + HudLines.Top()); }
        yield return Until(() => !EventDirector.Instance.Running, 400f, "the storm to end", false); yield return Game(15f); yield return Aim(() => low, 2f, 60); yield return Shot("drifts", 8); Note("drifts: " + fx.DriftCount + ", sand left " + fx.Model.DustLeft.ToString("F2"));
        // reservoir
        if (FishingManager.Instance != null && FishingManager.Instance.Pond != null) { Vector3 pond = FishingManager.Instance.Pond.position; yield return FxLook(pond + new Vector3(9f, 0f, 3f), pond, "reservoir"); }
        // the camp in the red dunes
        var ow = OpenWorld.Instance; Transform camp = null; if (ow != null) ow.Places.TryGetValue("red_dunes", out camp); if (camp != null) { c.ApplyRemote(c.Day, 0.53f, Weather.Sunny); Vector3 f = camp.TransformPoint(WorldPlaces.CampFireSpot); yield return FxLook(f + camp.forward * 5f + camp.right * 2f, f + Vector3.up * 0.7f, "camp_red_dunes", 5f); }
    }

    private IEnumerator FxDeltaBody()
    {
        var c = WorldClock.Instance; Fast(); var ow = OpenWorld.Instance; Need(ow != null && ow.IsBuilt, "no world");
        foreach (var name in new[] { "canal", "river", "drain" })
        {
            Vector3 best = Vector3.zero; Vector3 dir = Vector3.forward; float bd = 1e9f, half = 6f;
            foreach (var l in ow.Shape.Lines) if (l.def.name == name) for (int i = 1; i + 1 < l.pts.Count; i++) { float d = Flat(l.pts[i], ow.Layout.Center); if (d < bd && d > 90f) { bd = d; best = l.pts[i]; dir = l.pts[i + 1] - l.pts[i]; half = l.def.half + l.def.bank; } }
            if (bd > 1e8f) { Note("no " + name); continue; }
            dir.y = 0f; dir.Normalize(); Vector3 side = Vector3.Cross(Vector3.up, dir); Vector3 bank = best + side * (half + 1.5f); Vector3 at = best + dir * 14f; at.y = Build.GroundY(bank) - 1f;
            c.ApplyRemote(c.Day, 0.25f, Weather.Sunny); yield return FxLook(bank, at, name + "_noon", 3f);
            if (name == "river") continue;
            c.ApplyRemote(c.Day, 0.03f, Weather.Sunny); yield return Game(16f); yield return Shot(name + "_dawn_mist", 8); Note(name + ": shore points " + WaterLook.ShorePoints + ", mist " + WeatherFX.Instance.Model.Mist.ToString("F2") + ", live " + MazraaFx.Live(FxKind.Mist));
            c.ApplyRemote(c.Day, 0.6f, Weather.Sunny); yield return Game(8f); yield return Shot(name + "_fireflies", 8); Note(name + ": fireflies " + MazraaFx.Live(FxKind.Firefly) + ", value " + WeatherFX.Instance.Model.Fireflies.ToString("F2"));
        }
    }
}
#if MAZRAA_URP
/// <summary>The phone picture has no custom passes: the pixel hunt reads nothing there.</summary>
public class NanSpy { public string label = "", report = "nothing read"; public static string At(int frame, bool post) { return "not read"; } public static NanSpy Install(SladePlaytest o) { return new NanSpy(); } public static void Remove() { } public static string Opaque() { return "?"; } }
#else
/// <summary>Reads the picture back before the post-processing (and before the transparent things) and looks for broken pixels
/// (NaN, infinite): how many, where on the screen and which object is there. One such pixel is enough to blacken a whole frame.</summary>
public class NanSpy : CustomPass
{
    public string label = "", report = "nothing read";
    private SladePlaytest owner; private bool afterAll; private int read, bad, told;
    private static NanSpy a, b; private static readonly Dictionary<int, string> lumOpaque = new Dictionary<int, string>(), lumPost = new Dictionary<int, string>();
    public static string At(int frame, bool post) { string v; return (post ? lumPost : lumOpaque).TryGetValue(frame, out v) ? v : "not drawn"; }
    public static NanSpy Install(SladePlaytest o)
    {
        a = new NanSpy { name = "NaN spy", owner = o, afterAll = true }; b = new NanSpy { name = "NaN spy opaque", owner = o };
        CustomPassVolume.RegisterGlobalCustomPass(CustomPassInjectionPoint.BeforePostProcess, a); CustomPassVolume.RegisterGlobalCustomPass(CustomPassInjectionPoint.BeforePreRefraction, b);
        return a;
    }
    public static void Remove()
    {
        if (a == null) return;
        CustomPassVolume.UnregisterGlobalCustomPass(CustomPassInjectionPoint.BeforePostProcess, a); CustomPassVolume.UnregisterGlobalCustomPass(CustomPassInjectionPoint.BeforePreRefraction, b);
        a = b = null;
    }
    protected override void Execute(CustomPassContext ctx)
    {
        Camera cam = ctx.hdCamera.camera; if (cam.targetTexture != null || a == null) return;
        var s = new Shot3 { spy = this, frame = Time.frameCount, label = a.label, format = ctx.cameraColorBuffer.rt.graphicsFormat.ToString(), at = cam.transform.position, turn = cam.transform.rotation, fov = cam.fieldOfView,
            w = ctx.hdCamera.actualWidth, h = ctx.hdCamera.actualHeight, tw = ctx.cameraColorBuffer.rt.width };
        ctx.cmd.RequestAsyncReadback(ctx.cameraColorBuffer.rt, s.Done);
    }
    private class Shot3
    {
        public NanSpy spy; public string label, format; public Vector3 at; public Quaternion turn; public float fov; public int w, h, tw, frame;
        private float green;   // mean brightness of the raw picture (every 8th pixel each way)
        private int n, fx, fy; private long sx, sy; private string first = "";
        private void Hit(int x, int y, string v) { if (n++ == 0) { fx = x; fy = y; first = v; } sx += x; sy += y; }
        public void Done(AsyncGPUReadbackRequest r)
        {
            if (r.hasError) { if (spy.told++ < 2) spy.owner.Tell("NaN spy: read-back failed"); return; }
            if (format.Contains("B10G11R11"))
            {
                uint[] d = r.GetData<uint>().ToArray();
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { uint v = d[y * tw + x]; if ((x & 7) == 0 && (y & 7) == 0) { uint g = (v >> 11) & 0x7FFu; green += (1f + (g & 63u) / 64f) * Mathf.Pow(2f, (int)(g >> 6) - 15); } if ((v & 0x7C0u) == 0x7C0u || (v & 0x3E0000u) == 0x3E0000u || (v & 0xF8000000u) == 0xF8000000u) Hit(x, y, v.ToString("X8")); }
            }
            else if (format.Contains("R16G16B16A16"))
            {
                ushort[] d = r.GetData<ushort>().ToArray();
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = (y * tw + x) * 4; if ((d[i] & 0x7C00) == 0x7C00 || (d[i + 1] & 0x7C00) == 0x7C00 || (d[i + 2] & 0x7C00) == 0x7C00) Hit(x, y, d[i].ToString("X4") + " " + d[i + 1].ToString("X4") + " " + d[i + 2].ToString("X4")); }
            }
            else { if (spy.told++ < 2) spy.owner.Tell("NaN spy: unknown format " + format); return; }
            (spy.afterAll ? lumPost : lumOpaque)[frame] = (green / Mathf.Max(1, w * h / 64f)).ToString("F3");
            spy.read++; if (n > 0) spy.bad++;
            if (n == 0) { spy.report = spy.bad + " of " + spy.read + " pictures, format " + format; return; }
            spy.report = spy.bad + " of " + spy.read + " pictures, format " + format;
            if (spy.told++ > 25) return;
            float px = (fx + 0.5f) / w * 2f - 1f, py = 1f - (fy + 0.5f) / h * 2f;
            spy.owner.Tell("BROKEN PIXELS " + (spy.afterAll ? "before post" : "after opaque") + ": " + n + ", first " + fx + "," + fy + " of " + w + "x" + h + " value " + first + ", middle " + (sx / n) + "," + (sy / n)
                + ", there: " + There(px, py) + ", or upside down: " + There(px, -py) + " | " + label);
        }
        private string There(float px, float py)
        {
            float th = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad); RaycastHit hit;
            Vector3 dir = turn * new Vector3(px * th * w / h, py * th, 1f).normalized;
            return Physics.Raycast(at, dir, out hit, 3000f) ? hit.collider.name + " at " + hit.distance.ToString("F1") + " m" : "sky";
        }
    }
    public static string Opaque() { return b != null ? b.report : "?"; }
}
public partial class SladePlaytest { public void Tell(string s) { Note(s); } }
#endif
#endif
