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
}
#endif
