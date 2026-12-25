#if UNITY_5_3_OR_NEWER
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

/// <summary>Scenario "lookdiag": writes what every material, light and volume really is at run time (look_*.txt) and a few lighting A/B pictures.</summary>
public partial class SladePlaytest
{
    private static string LPath(Transform t) { string s = t.name; int n = 0; while (t.parent != null && n++ < 3) { t = t.parent; s = t.name + "/" + s; } return s; }
    private static string Col(Color c) { return c.r.ToString("F2") + "," + c.g.ToString("F2") + "," + c.b.ToString("F2") + (c.a < 0.99f ? "," + c.a.ToString("F2") : ""); }

    private void DumpLook(string file)
    {
        var b = new StringBuilder();
        var sun = RenderSettings.sun;
        b.AppendLine("scene " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + " preset " + GraphicsEnhancer.Preset + " quality " + QualitySettings.names[QualitySettings.GetQualityLevel()]
            + " sunRef " + HdrpLook.SunReference + " exposure " + (HdrpLook.Instance != null ? HdrpLook.Instance.AppliedExposureEV.ToString("F2") : "?") + " ambient " + (HdrpLook.Instance != null ? HdrpLook.Instance.AppliedAmbient.ToString("F2") : "?")
            + " fog " + RenderSettings.fog + " " + RenderSettings.fogDensity + " " + Col(RenderSettings.fogColor) + " clock " + (WorldClock.Instance != null ? WorldClock.Instance.TimeText() : "none"));
        b.AppendLine("== lights");
        foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var hd = l.GetComponent<HDAdditionalLightData>();
            b.AppendLine((l.isActiveAndEnabled ? "on  " : "off ") + l.type + " " + LPath(l.transform) + " I " + l.intensity.ToString("F2") + " col " + Col(l.color) + " range " + l.range + " rot " + l.transform.eulerAngles + " shadows " + l.shadows + " " + (l == sun ? "SUN " : "") + (hd != null ? "hd dimmer " + hd.shadowDimmer + " volDimmer " + hd.volumetricDimmer + " useTemp " + l.useColorTemperature + " K " + l.colorTemperature : "NO HD DATA"));
        }
        b.AppendLine("== volumes");
        foreach (var v in FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            b.Append((v.isActiveAndEnabled ? "on  " : "off ") + LPath(v.transform) + " global " + v.isGlobal + " prio " + v.priority + " weight " + v.weight + ":");
            var p = v.sharedProfile; if (p != null) foreach (var c in p.components) b.Append(" " + c.GetType().Name + (c.active ? "" : "(off)"));
            b.AppendLine();
        }
        b.AppendLine("== terrains");
        foreach (var t in Terrain.activeTerrains)
        {
            b.Append(t.name + " material " + (t.materialTemplate != null ? t.materialTemplate.name + " [" + t.materialTemplate.shader.name + "]" : "none") + " layers:");
            foreach (var l in t.terrainData.terrainLayers) b.Append(" " + (l != null ? l.name + "(" + (l.diffuseTexture != null ? l.diffuseTexture.name : "NO TEX") + " tile " + l.tileSize.x + " metal " + l.metallic + " smooth " + l.smoothness + ")" : "null"));
            b.AppendLine(" details " + t.terrainData.detailPrototypes.Length + " trees " + t.terrainData.treePrototypes.Length);
        }
        b.AppendLine("== materials (count | shader | material | colour | texture | emissive | metallic smooth | example)");
        var seen = new Dictionary<string, int>(); var example = new Dictionary<string, string>();
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r is ParticleSystemRenderer) continue;
            foreach (var m in r.sharedMaterials)
            {
                string k;
                if (m == null) k = "NULL MATERIAL";
                else
                {
                    Texture tex = Rp.GetBaseMap(m); Color e = m.HasProperty("_EmissiveColor") ? m.GetColor("_EmissiveColor") : Color.black;
                    k = (m.shader != null ? m.shader.name + (m.shader.isSupported ? "" : " UNSUPPORTED") : "NO SHADER") + " | " + m.name.Replace(" (Instance)", "") + " | " + Col(Rp.GetColor(m)) + " | " + (tex != null ? tex.name : "-") + " | " + (e.maxColorComponent > 0.001f ? Col(e) : "-")
                        + " | " + (m.HasProperty("_Metallic") ? m.GetFloat("_Metallic").ToString("F1") : "?") + " " + (m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness").ToString("F1") : "?")
                        + (m.HasProperty("_SurfaceType") && m.GetFloat("_SurfaceType") > 0.5f ? " transparent" : "") + (m.HasProperty("_MaskMap") && m.GetTexture("_MaskMap") != null ? " mask" : "") + (m.HasProperty("_NormalMap") && m.GetTexture("_NormalMap") != null ? " normal" : "");
                }
                int n; seen.TryGetValue(k, out n); seen[k] = n + 1; if (n == 0) example[k] = LPath(r.transform);
            }
        }
        var keys = new List<string>(seen.Keys); keys.Sort((x, y) => seen[y].CompareTo(seen[x]));
        foreach (var k in keys) b.AppendLine(seen[k] + " | " + k + " | " + example[k]);
        System.IO.File.WriteAllText(System.IO.Path.Combine(dir, file), b.ToString());
        Note(file + ": " + keys.Count + " materials");
    }

    private string SunLine()
    {
        var s = RenderSettings.sun; var c = WorldClock.Instance;
        return (c != null ? c.TimeText() : "") + " sun I " + (s != null ? s.intensity.ToString("F3") + " col " + Col(s.color) + " rot " + s.transform.eulerAngles : "none") + " exposure " + (HdrpLook.Instance != null ? HdrpLook.Instance.AppliedExposureEV.ToString("F2") : "?")
            + " ambient " + (HdrpLook.Instance != null ? HdrpLook.Instance.AppliedAmbient.ToString("F2") : "?") + " night " + (DayNightCycle.Instance != null && DayNightCycle.Instance.IsNight);
    }

    private IEnumerator LookDiagTitle()
    {
        RealTime(); yield return Until(() => !LoadingScreen.Visible && GameMenu.IsOpen, 240f, "the title screen"); yield return Real(2f);
        DumpLook("look_title.txt"); Note("title: " + SunLine());
    }

    private IEnumerator LookDiagBody()
    {
        Fast(); yield return Game(4f);
        var c = WorldClock.Instance; Vector3 at = FarmFields.Instance.GridCenter; Vector3 from = at + new Vector3(-26f, 9f, -26f);
        var mc = Camera.main; Vector3 eye = mc != null ? mc.transform.position + Vector3.up * 0.3f : at + new Vector3(-14f, 1.7f, -30f);
        Note("grass: " + (FoliageGrass.Instance != null ? FoliageGrass.Instance.InstanceCount + " tufts, drawn " + FoliageGrass.Instance.DrawnLastFrame : "none") + ", farm look dressed " + FarmLook.Dressed);
        c.ApplyRemote(c.Day, 0.25f, Weather.Sunny); yield return Game(3f);
        DumpLook("look_farm_noon.txt"); Note("noon: " + SunLine());
        yield return Tour("day_1200", from, at);
        yield return Tour("eye_1200", eye, at + Vector3.up * 2f);
        var pen = AnimalPen.Instance; if (pen != null) { Vector3 p = pen.transform.position + Vector3.up; yield return Tour("pen_close", p + new Vector3(4f, 2f, 4f), p); }
        yield return Tour("far_1200", at + new Vector3(-120f, 45f, -120f), at);
        foreach (float h in new[] { 0.02f, 0.06f, 0.125f, 0.44f, 0.48f, 0.5f, 0.52f, 0.75f })
        {
            c.ApplyRemote(c.Day, h, Weather.Sunny); yield return Game(3f); Note(Mathf.RoundToInt(h * 100f) + "%: " + SunLine());
            yield return Tour("day_" + Mathf.RoundToInt(h * 1000f).ToString("000"), from, at);
        }
        DumpLook("look_farm_night.txt");
        yield return Tour("eye_night", eye, at + Vector3.up * 2f);
        c.ApplyRemote(c.Day, 0.47f, Weather.Sunny); yield return Game(3f); yield return Tour("eye_dusk", eye, at + Vector3.up * 2f);
        c.ApplyRemote(c.Day, 0.25f, Weather.Rain); yield return Game(12f); Note("rain: " + SunLine()); yield return Tour("rain_1200", from, at);
        c.ApplyRemote(c.Day, 0.25f, Weather.Sunny); yield return Game(10f);
    }

    /// <summary>Numbers that decide the picture: exposure, light, sky, fog, every override of the environment profile, cameras.</summary>
    private string LookNumbers()
    {
        var b = new StringBuilder(); var h = HdrpLook.Instance; var s = RenderSettings.sun;
        b.Append("EV " + HdrpLook.TargetExposureEV.ToString("F3") + " applied " + (h != null ? h.AppliedExposureEV.ToString("F3") : "?") + " level " + HdrpLook.LightLevel.ToString("F4") + " ref " + HdrpLook.SunReference.ToString("F4")
            + " sun " + (s != null ? s.intensity.ToString("F4") + " unit " + s.lightUnit + " en " + s.enabled + " hd " + (s.GetComponent<HDAdditionalLightData>() != null) : "NULL")
            + " sky " + Col(HdrpLook.SkyZenith) + " / " + Col(HdrpLook.SkyHorizon) + " ts " + Time.timeScale + " dirLights " + CountDir());
        if (h != null && h.Environment != null && h.Environment.sharedProfile != null)
            foreach (var c in h.Environment.sharedProfile.components)
            {
                if (c == null) { b.Append(" | NULL COMPONENT"); continue; }
                b.Append(" | " + c.GetType().Name + (c.active ? "" : "(off)") + ":");
                foreach (var p in c.parameters) if (p != null && p.overrideState) { object v = null; try { v = p.GetType().GetProperty("value").GetValue(p, null); } catch (Exception) { } b.Append(" " + (v is Color ? Col((Color)v) : v)); }
            }
        else b.Append(" | NO ENVIRONMENT PROFILE");
        foreach (var cam in Camera.allCameras) { var hc = cam.GetComponent<HDAdditionalCameraData>(); b.Append(" | cam " + cam.name + " depth " + cam.depth + " hdr " + cam.allowHDR + " hd " + (hc != null ? "clear " + hc.clearColorMode + " mask " + hc.volumeLayerMask.value + " aa " + hc.antialiasing : "NONE")); }
        return b.ToString();
    }
    private static int CountDir() { int n = 0; foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional && l.isActiveAndEnabled) n++; return n; }

    /// <summary>Scenario "loaddiag": the picture before and after loading a save, with the numbers, then one switch at a time to find what whites it out.</summary>
    private IEnumerator LoadDiagBody()
    {
        Fast(); yield return Game(4f);
        DumpLook("look_before_load.txt"); Note("before: " + LookNumbers()); yield return Shot("before_load");
        yield return SaveBody(); yield return LoadBody();
        DumpLook("look_after_load.txt"); Note("after: " + LookNumbers()); Note("flat after load " + lastFlat.ToString("F2"));
        var env = HdrpLook.Instance.Environment.sharedProfile;
        var vol = new GameObject("Load AB Volume").AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 3000f; vol.weight = 1f;
        var prof = ScriptableObject.CreateInstance<VolumeProfile>(); vol.sharedProfile = prof;
        var ex = prof.Add<Exposure>(true); ex.mode.Override(ExposureMode.Fixed); ex.fixedExposure.Override(HdrpLook.TargetExposureEV + 5f);
        yield return Ab("ab_exposure_plus5"); ex.active = false;
        var bl = prof.Add<Bloom>(true); bl.intensity.Override(0f); yield return Ab("ab_bloom_off"); bl.active = false;
        var fg = prof.Add<Fog>(true); fg.enabled.Override(false); yield return Ab("ab_fog_off"); fg.active = false;
        var cl = prof.Add<VolumetricClouds>(true); cl.enable.Override(false); yield return Ab("ab_clouds_off"); cl.active = false;
        var tm = prof.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.None); yield return Ab("ab_tonemap_none"); tm.active = false;
        var ve = prof.Add<VisualEnvironment>(true); ve.skyAmbientMode.Override(SkyAmbientMode.Static); yield return Ab("ab_ambient_static"); ve.active = false;
        var ve2 = prof.Add<IndirectLightingController>(true); ve2.indirectDiffuseLightingMultiplier.Override(0f); ve2.reflectionLightingMultiplier.Override(0f); yield return Ab("ab_indirect_zero"); ve2.active = false;
        var sun = RenderSettings.sun; if (sun != null) { sun.enabled = false; yield return Ab("ab_sun_off"); sun.enabled = true; }
        foreach (var v in FindObjectsByType<Volume>(FindObjectsSortMode.None)) if (v != vol && v.priority >= 50f) v.enabled = false;
        yield return Ab("ab_post_volumes_off");
        foreach (var v in FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None)) v.enabled = true;
        HdrpLook.Instance.Environment.enabled = false; yield return Ab("ab_environment_volume_off"); HdrpLook.Instance.Environment.enabled = true;
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type != LightType.Directional) l.enabled = false;
        yield return Ab("ab_lamps_off");
        Destroy(vol.gameObject);
    }
    private IEnumerator Ab(string name) { yield return Real(1.5f); yield return RawShot(name); Note(name + ": flat " + lastFlat.ToString("F2") + " brightness " + lastBrightness.ToString("F0")); }

    /// <summary>Scenario "grounddiag": the same shadow on the ground with the sky light fed to the terrain in different ways (which one fills it?).</summary>
    private IEnumerator GroundDiagBody()
    {
        Fast(); yield return Game(4f);
        var c = WorldClock.Instance; c.ApplyRemote(c.Day, 0.25f, Weather.Sunny); yield return Game(3f);
        var well = GameObject.Find("Well"); Vector3 at = well != null ? well.transform.position : FarmFields.Instance.GridCenter; Vector3 from = at + new Vector3(-6f, 4f, -6f);
        Transform fuel = null;   // no "out var" in here: the compiler of the test rig (mcs) crashes on it in an iterator
        Vector3 far = OpenWorld.Instance != null && OpenWorld.Instance.Places.TryGetValue("fuel", out fuel) && fuel != null ? fuel.position : at;
        string[] names = { "fed", "own", "own_not_instanced", "fed_not_instanced", "own_flushed", "own_toggled" };
        for (int v = 0; v < names.Length; v++)
        {
            GroundLook.FeedAmbient = v == 0 || v == 3;
            foreach (var t in Terrain.activeTerrains) { t.drawInstanced = v < 2 || v > 3; if (v == 4) t.Flush(); if (v == 5) { t.enabled = false; t.enabled = true; } }
            GroundLook.SyncAmbient(true); yield return Real(1f);
            yield return Tour("well_" + names[v], from, at); Note(names[v] + ": core " + lastBrightness.ToString("F1") + " ambient " + Amb() + " lightmap " + string.Join(",", Array.ConvertAll(Terrain.activeTerrains, t => t.lightmapIndex.ToString())));
            yield return Tour("tile_" + names[v], far + new Vector3(-30f, 14f, -30f), far); Note(names[v] + ": tile " + lastBrightness.ToString("F1"));
        }
        GroundLook.FeedAmbient = true; GroundLook.SyncAmbient(true);
    }

    /// <summary>Scenario "loaddiag2": load the save several times, each time with one thing switched off from before the load, and sample the picture over 8 s.</summary>
    private IEnumerator LoadDiag2Body()
    {
        Fast(); yield return Game(4f); yield return SaveBody();
        var go = new GameObject("Load AB Volume"); DontDestroyOnLoad(go); var vol = go.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 3000f; vol.weight = 1f;
        var prof = ScriptableObject.CreateInstance<VolumeProfile>(); vol.sharedProfile = prof;
        var ind = prof.Add<IndirectLightingController>(true); ind.indirectDiffuseLightingMultiplier.Override(0f); ind.reflectionLightingMultiplier.Override(0f); ind.active = false;
        var fg = prof.Add<Fog>(true); fg.enabled.Override(false); fg.active = false;
        var bl = prof.Add<Bloom>(true); bl.intensity.Override(0f); bl.active = false;
        var ssr = prof.Add<ScreenSpaceReflection>(true); ssr.enabled.Override(false); ssr.active = false;
        var ao = prof.Add<ScreenSpaceAmbientOcclusion>(true); ao.intensity.Override(0f); ao.active = false;
        var cs = prof.Add<ContactShadows>(true); cs.enable.Override(false); cs.active = false;
        var ve = prof.Add<VisualEnvironment>(true); ve.skyAmbientMode.Override(SkyAmbientMode.Static); ve.active = false;
        string[] names = { "none", "indirect0", "fog_off", "bloom_off", "ssr_ao_contact_off", "ambient_static", "sun_off", "taa_off", "lamps_off", "none_again" };
        for (int v = 0; v < names.Length; v++)
        {
            ind.active = v == 1; fg.active = v == 2; bl.active = v == 3; ssr.active = ao.active = cs.active = v == 4; ve.active = v == 5;
            Need(SaveSlots.Load(2), "load refused"); RealTime(); walker = null; yield return Real(1f);
            yield return Until(() => !LoadingScreen.Visible && !GameMenu.IsOpen && EconomyManager.Instance != null && WorldClock.Instance != null && Body != null, 240f, "the loaded farm");
            int f0 = Time.frameCount; float t0 = Time.realtimeSinceStartup;
            foreach (float wait in new[] { 0.2f, 1.3f, 2.5f, 4f })
            {
                if (v == 6 && RenderSettings.sun != null) RenderSettings.sun.enabled = false;
                if (v == 7) foreach (var cam in Camera.allCameras) { var hc = cam.GetComponent<HDAdditionalCameraData>(); if (hc != null) hc.antialiasing = HDAdditionalCameraData.AntialiasingMode.None; }
                if (v == 8) foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (l.type != LightType.Directional) l.gameObject.SetActive(false);
                yield return Real(wait); yield return RawShot("load_" + names[v]);
                var sun = RenderSettings.sun; var sh = RenderSettings.ambientProbe; int lit = 0; float sumI = 0f;
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.isActiveAndEnabled && l.type != LightType.Directional) { lit++; sumI += l.intensity; }
                Note(names[v] + " t " + (Time.realtimeSinceStartup - t0).ToString("F1") + " s frame " + (Time.frameCount - f0) + ": brightness " + lastBrightness.ToString("F0") + " flat " + lastFlat.ToString("F2")
                    + " sun " + (sun != null ? sun.intensity.ToString("F3") + (sun.enabled ? "" : " OFF") : "null") + " EV " + (HdrpLook.Instance != null ? HdrpLook.Instance.AppliedExposureEV.ToString("F2") : "?")
                    + " level " + HdrpLook.LightLevel.ToString("F3") + " night " + (DayNightCycle.Instance != null && DayNightCycle.Instance.IsNight) + " alt " + (DayNightCycle.Instance != null ? DayNightCycle.Instance.SunAltitude.ToString("F1") : "?")
                    + " lampsOn " + lit + " sumI " + sumI.ToString("F0") + " ambSH " + sh[0, 0].ToString("F3") + "," + sh[1, 0].ToString("F3") + "," + sh[2, 0].ToString("F3") + " clock " + WorldClock.Instance.TimeText() + " ts " + Time.timeScale);
            }
        }
        Destroy(go);
    }

    private static string Amb() { var sh = RenderSettings.ambientProbe; return sh[0, 0].ToString("F3") + "," + sh[1, 0].ToString("F3") + "," + sh[2, 0].ToString("F3"); }
    /// <summary>Scenario "loaddiag3": the ambient probe frame by frame after loading, then a forced sky update.</summary>
    private IEnumerator LoadDiag3Body()
    {
        Fast(); yield return Game(4f); Note("first boot ambient " + Amb()); yield return SaveBody();
        for (int round = 0; round < 2; round++)
        {
            Need(SaveSlots.Load(2), "load refused"); RealTime(); walker = null;
            var b = new StringBuilder("round " + round + " ambient per frame:");
            for (int i = 0; i < 40; i++) { yield return null; b.Append(" " + (LoadingScreen.Visible ? "L" : "") + Amb().Split(',')[0]); }
            Note(b.ToString());
            yield return Until(() => !LoadingScreen.Visible && !GameMenu.IsOpen && EconomyManager.Instance != null && WorldClock.Instance != null && Body != null, 240f, "the loaded farm");
            yield return Real(1f); yield return RawShot("loaded_" + round); Note("round " + round + " loaded: ambient " + Amb() + " brightness " + lastBrightness.ToString("F0"));
            if (round == 0)
            {
                var hd = RenderPipelineManager.currentPipeline as HDRenderPipeline; if (hd != null) hd.RequestSkyEnvironmentUpdate();
                yield return Real(2f); yield return RawShot("after_sky_update"); Note("after RequestSkyEnvironmentUpdate: ambient " + Amb() + " brightness " + lastBrightness.ToString("F0"));
            }
        }
        yield return Tap(UnityEngine.InputSystem.Key.L, 0.5f); yield return Real(6f); yield return RawShot("other_language"); Note("after language switch: ambient " + Amb() + " brightness " + lastBrightness.ToString("F0") + " title " + GameMenu.OnTitle);
    }

    private static string StackNow()
    {
        var st = VolumeManager.instance.stack; if (st == null) return "no stack";
        var ve = st.GetComponent<VisualEnvironment>(); var ex = st.GetComponent<Exposure>(); var gs = st.GetComponent<GradientSky>(); var fg = st.GetComponent<Fog>(); var tm = st.GetComponent<Tonemapping>();
        var h = HdrpLook.Instance; var v = h != null ? h.Environment : null;
        return "stack sky " + ve.skyType.value + " ambient " + ve.skyAmbientMode.value + " exposure " + ex.mode.value + " " + ex.fixedExposure.value.ToString("F2") + " gradTop " + Col(gs.top.value) + " fog " + fg.enabled.value + " " + fg.colorMode.value + " tone " + tm.mode.value
            + " | env volume " + (v == null ? "NULL" : "enabled " + v.enabled + " active " + v.isActiveAndEnabled + " global " + v.isGlobal + " weight " + v.weight + " prio " + v.priority + " layer " + v.gameObject.layer + " profile " + (v.sharedProfile != null) + " scene " + v.gameObject.scene.name)
            + " | amb " + Amb();
    }
    /// <summary>Scenario "loaddiag4": what the volume stack holds before and after loading; then the environment volume is switched off and on.</summary>
    private IEnumerator LoadDiag4Body()
    {
        Fast(); yield return Game(4f); Note("first boot: " + StackNow()); yield return SaveBody();
        Need(SaveSlots.Load(2), "load refused"); RealTime(); walker = null; yield return Real(1f);
        yield return Until(() => !LoadingScreen.Visible && !GameMenu.IsOpen && EconomyManager.Instance != null && WorldClock.Instance != null && Body != null, 240f, "the loaded farm");
        yield return Real(1f); yield return RawShot("loaded"); Note("loaded: " + StackNow() + " brightness " + lastBrightness.ToString("F0"));
        var b = new StringBuilder("volumes:"); foreach (var v in FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { b.Append(" [" + v.name + " en " + v.isActiveAndEnabled + " prio " + v.priority + " w " + v.weight + ":"); if (v.sharedProfile != null) foreach (var c in v.sharedProfile.components) b.Append(" " + (c == null ? "NULL" : c.GetType().Name)); b.Append("]"); }
        Note(b.ToString());
        var env = HdrpLook.Instance.Environment; env.enabled = false; yield return null; yield return null; env.enabled = true;
        yield return Real(2f); yield return RawShot("after_volume_toggle"); Note("after env volume off/on: " + StackNow() + " brightness " + lastBrightness.ToString("F0"));
    }
}
#endif
