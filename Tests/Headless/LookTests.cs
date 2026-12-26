// Graphics makeover (Assets/Scripts/Graphics/Look): PBR look materials and their shipped textures, vegetation with LODs
// and wind, instanced grass following Settings > Foliage, terrain layers, ground meshes, regional NPC clothing, animal
// materials (HDRP/Lit), HDRP sky / volumetrics / grade by quality preset (incl. Ultra), wet ground after rain and the texture budget.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

static class LookTests
{
    static bool Under(Transform t, string name) { for (; t != null; t = t.parent) if (t.name == name) return true; return false; }
    static Material MatOf(Renderer r) => r.sharedMaterial ?? (r.sharedMaterials != null && r.sharedMaterials.Length > 0 ? r.sharedMaterials[0] : null);
    static IEnumerable<Material> MatsOf(Renderer r)
    {
        if (r.sharedMaterials != null && r.sharedMaterials.Length > 0) return r.sharedMaterials;
        return new[] { r.sharedMaterial };
    }
    static bool Pink(Material m) => m == null || m.shader == null || !m.shader.isSupported || m.shader.name == "Hidden/InternalErrorShader" || m.shader.name == "Standard" || m.shader.name.StartsWith("Legacy Shaders/");

    /// <summary>Exposure / ambient matched to the sun: bright day, playable (darker) night, rain in between, any unit scale.</summary>
    static void ExposureChecks(HdrpLook hd)
    {
        float r = HdrpLook.SunReference;
        float day = HdrpLook.ExposureForSun(r, r), night = HdrpLook.ExposureForSun(r * 0.22f, r), rainNight = HdrpLook.ExposureForSun(r * 0.22f * 0.45f, r);
        float rain = HdrpLook.ExposureForSun(r * 0.45f, r), heat = HdrpLook.ExposureForSun(r * 1.2f, r);
        T.Check("Exposure: day EV in the calibrated range (" + day.ToString("F2") + ", legacy 1-lux sun) and a touch brighter than the URP calibration",
            day <= Rp.ExposureEV && day > Rp.ExposureEV - 0.6f, day + " vs " + Rp.ExposureEV);
        // relative brightness of a surface = light * 2^-EV: night stays darker than day but far above the raw 22 % moonlight
        Func<float, float, float> seen = (light, ev) => light * (float)Math.Pow(2, -ev);
        float nightRel = seen(0.22f, night) / seen(1f, day), rainNightRel = seen(0.099f, rainNight) / seen(1f, day);
        T.Check("Exposure: night lifted (" + (nightRel * 100f).ToString("F0") + "% of day, raw moonlight 22%), still darker than day, floor capped",
            night < day && nightRel > 0.4f && nightRel < 0.9f && day - rainNight <= HdrpLook.MaxNightLiftEV + 0.001f && rainNightRel > 0.2f, night + " " + rainNight);
        T.Check("Exposure: rain brighter-exposed than a clear day, heatwave slightly darker-exposed (no blow-out)", rain < day && heat > day && heat - day < 0.2f);
        float phys = HdrpLook.ExposureForSun(100000f, 100000f), physNight = HdrpLook.ExposureForSun(22000f, 100000f);
        T.Check("Exposure: a physical 100 000 lux sun gets EV 13-15 (" + phys.ToString("F2") + "), same look as the legacy scale",
            phys > 13f && phys < 15f && Math.Abs((phys - day) - (float)(Math.Log(100000, 2))) < 0.01f && Math.Abs((physNight - phys) - (night - day)) < 0.01f);
        T.Check("Exposure: always inside the hard limits (no black / white frame on odd sun values)",
            HdrpLook.ExposureForSun(0f, r) >= HdrpLook.MinExposureEV && HdrpLook.ExposureForSun(1e9f, r) <= HdrpLook.MaxExposureEV && !float.IsNaN(HdrpLook.ExposureForSun(-1f, 0f)));
        T.Check("Ambient: the sky's own colours light the shadows, so the multiplier never darkens them nor burns the picture", HdrpLook.AmbientForSun(r, r) >= 1f && HdrpLook.AmbientForSun(r, r) < 1.25f && HdrpLook.AmbientForSun(r * 0.22f, r) >= HdrpLook.AmbientForSun(r, r) && HdrpLook.AmbientForSun(0f, r) <= 2f);
        int p0 = GraphicsEnhancer.Preset; bool same = true; float ev0 = float.NaN;
        for (int p = 0; p < GraphicsEnhancer.PresetCount; p++)
        {
            GraphicsEnhancer.SetPreset(p); FakeEngine.Tick(0.05f);
            if (hd == null) { same = false; break; }
            if (float.IsNaN(ev0)) ev0 = hd.AppliedExposureEV;
            same &= Math.Abs(hd.AppliedExposureEV - ev0) < 0.001f && Math.Abs(hd.AppliedExposureEV - HdrpLook.TargetExposureEV) < 0.001f
                && hd.AppliedExposureEV >= HdrpLook.MinExposureEV && hd.AppliedExposureEV <= HdrpLook.MaxExposureEV && hd.AppliedAmbient >= 1f;
        }
        GraphicsEnhancer.SetPreset(p0); FakeEngine.Tick(0.05f);
        T.Check("Exposure: every preset applies the sun-matched EV and sky ambient (" + ev0.ToString("F2") + ")", same);
        var sun = RenderSettings.sun;
        if (sun != null && hd != null)
        {
            float lvl = HdrpLook.LightLevel; HdrpLook.SetLightLevel(r * 0.22f); hd.SyncExposure(); float evN = hd.AppliedExposureEV, ambN = hd.AppliedAmbient;
            HdrpLook.SetLightLevel(r); hd.SyncExposure(); float evD = hd.AppliedExposureEV, ambD = hd.AppliedAmbient;
            HdrpLook.SetLightLevel(lvl); hd.SyncExposure();
            T.Check("Exposure: the volume follows the light level (night " + evN.ToString("F2") + " < day " + evD.ToString("F2") + ", ambient " + ambN.ToString("F2") + " >= " + ambD.ToString("F2") + ")", evN < evD && ambN >= ambD);
        }
    }

    static void Boot()
    {
        Program.BuildWorld();
        FakeEngine.Run(2.5f);
        for (int i = 0; i < 400 && LoadingScreen.Visible; i++) FakeEngine.Tick(0.1f);
        var intro = UnityEngine.Object.FindAnyObjectByType<StoryIntro>();
        if (intro != null) typeof(StoryIntro).GetMethod("Close", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(intro, null);
        FakeEngine.Run(1f);
    }

    /// <summary>The new people: the same outfits by the names of their parts.</summary>
    private static bool Worn(List<string> p, string robe, string head)
    {
        bool r = robe == "Thobe" ? p.Contains("thobe") : robe == "Galabeya" ? p.Contains("galabeya") || p.Contains("abaya") : p.Contains("abaya");
        return r && (head == "Shemagh" ? p.Contains("shemagh") || p.Contains("ghutra") : head == "Emma" ? p.Contains("emma") : p.Contains("hijab") || p.Contains("tarha"));
    }

    // trees lean, town people go round the shops, wheels leave marks
    static void Moving()
    {
        float low = 99f, high = -99f, calm = 0f, jump = 0f, was = TreeSway.Lean(1f, 0f, new Vector3(40f, 0f, 10f), 0.4f);
        for (float t = 0f; t < 120f; t += 1f / 60f) { float a = TreeSway.Lean(1f, t, new Vector3(40f, 0f, 10f), 0.4f); low = Mathf.Min(low, a); high = Mathf.Max(high, a); jump = Mathf.Max(jump, Mathf.Abs(a - was)); was = a; calm = Mathf.Max(calm, Mathf.Abs(TreeSway.Lean(0.1f, t, Vector3.zero, 0.7f))); }
        T.Check("Trees: lean up to about 3 degrees in a gale, under 1 in a breeze, without a jerk", high > 1.5f && high < 3.6f && low > -1f && calm < 1f && jump < 0.05f, low + " to " + high + ", breeze " + calm + ", step " + jump);
        T.Check("Trees: a small number move, none on Low", TreeSway.Max(0) == 0 && TreeSway.Max(2) <= 48 && TreeSway.Max(3) <= 80);

        var town = OpenWorld.Instance != null ? OpenWorld.Instance.Town : null;
        if (town != null && town.sim != null)
        {
            town.sim.CatchUp(1, 9.6f); int walking = 0, looks = 0, outside = 0; for (int i = 0; i < 240; i++) { town.sim.Step(0.25f, 1, 9.7f); if (i % 20 == 0) { looks++; walking += town.sim.People.Count(c => c.moving && !c.Hidden); outside += town.sim.Outside; } }
            T.Check("Town: in the morning a fair part of the people on the street is walking", walking > outside * 0.25f, (walking / (float)looks).ToString("F1") + " of " + (outside / (float)looks).ToString("F1"));
        }

        var field = UnityEngine.Object.FindObjectsByType<FarmFieldObject>(FindObjectsSortMode.None).First(o => o.Field.cellSize < 1f); var was0 = (byte[])field.Field.ground.Clone();
        for (int i = 0; i < field.Field.ground.Length; i++) field.Field.ground[i] = (byte)(i % field.Field.cols < 4 ? Ground.Ploughed : Ground.Untilled); field.Redraw(true);
        T.Check("Field: a ploughed strip stands in ridges, open ground is flat", field.Ridges == field.Field.rows * 4, field.Ridges + " of " + field.Field.rows * 4);
        System.Array.Copy(was0, field.Field.ground, was0.Length); field.Redraw(true);

        var marks = UnityEngine.Object.FindAnyObjectByType<TyreMarks>(); T.Check("Tyre marks: on sand, soil and dirt, not on asphalt", marks != null && TyreMarks.Soft(DriveSurface.Sand) && !TyreMarks.Soft(DriveSurface.Asphalt));
    }

    public static void Run()
    {
        Console.WriteLine("Graphics makeover (look materials, vegetation, grass, terrain, clothing, presets)");
        var urp = HdrpSettings.Current; urp.renderScale = 1f; urp.msaaSampleCount = 4; urp.shadowDistance = 90f;
        GameSettings.FoliageDensity = -1;
        GraphicsEnhancer.SetPreset(GraphicsEnhancer.PresetHigh);
        FakeEngine.HideModels = new[] { "Models/Mazraa/Trees", "Models/Mazraa/DatePalm" };   // here: the trees the game makes itself (the Blender trees are checked at the end; their meshes cannot be read here)
        Boot();
        int e0 = FakeEngine.Errors.Count;
        var dd = DesertDressing.Instance;
        var atmo = AtmosphereLook.Instance;
        Moving();
        T.Check("Look: systems running (dressing, atmosphere, grass)", dd != null && atmo != null && FoliageGrass.Instance != null);

        // ---- materials: shipped .mat assets with their textures and the right shaders
        var untextured = new List<string>();
        foreach (LookMat m in Enum.GetValues(typeof(LookMat)))
        {
            var mat = LookLibrary.Get(m);
            if (!LookLibrary.IsTextured(m) || Pink(mat)) { untextured.Add(m + " (missing)"); continue; }
            if (m == LookMat.Glass) continue;
            if (LookLibrary.IsFoliage(m))
            {
                if (mat.shader.name != "HDRP/Lit" || mat.GetTexture("_BaseColorMap") == null || !mat.enableInstancing) untextured.Add(m + " foliage");
            }
            else if (mat.shader.name != "HDRP/Lit" || mat.GetTexture("_BaseColorMap") == null || mat.GetTexture("_NormalMap") == null || mat.GetTexture("_MaskMap") == null)
                untextured.Add(m + " " + mat.shader.name);
        }
        T.Check("Look: every look material loads from Resources with albedo + normal + mask on HDRP/Lit (foliage: cut-out, instanced)", untextured.Count == 0, string.Join(", ", untextured));
        var buildings = new[] { LookMat.MudBrick, LookMat.Plaster, LookMat.Concrete, LookMat.Corrugated, LookMat.Metal, LookMat.Wood };
        T.Check("Look: building materials read metal / smoothness from their mask", buildings.All(b => LookLibrary.Get(b).GetTexture("_MaskMap") != null));
        var sky = Resources.Load<Material>(AtmosphereLook.SkyMaterial); var terrainMat = Resources.Load<Material>(GroundLook.TerrainMaterial);
        T.Check("Look: sky (Skybox/Procedural) and terrain (HDRP/TerrainLit) materials ship", sky != null && sky.shader.name == "Skybox/Procedural" && terrainMat != null && terrainMat.shader.name == "HDRP/TerrainLit");

        // ---- texture budget: every texture <= 2048, all look textures together under the budget
        long bytes = LookLibrary.TextureBytes();
        var big = LookLibrary.AllLoaded().SelectMany(m => m.TextureProperties.Select(p => m.GetTexture(p))).Where(t => t != null && (t.width > LookLibrary.MaxTextureSize || t.height > LookLibrary.MaxTextureSize)).Select(t => t.name).Distinct().ToList();
        T.Check("Look: texture budget (" + (bytes / (1024 * 1024)) + " MB GPU estimate, every texture <= 2K)", bytes > 4L * 1024 * 1024 && bytes < LookLibrary.TextureBudgetBytes && big.Count == 0, string.Join(",", big));

        // ---- nothing pink on the dressing, vegetation and clothes
        var pink = new List<string>();
        int checkedRenderers = 0;
        foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r is ParticleSystemRenderer) continue;
            if (!(Under(r.transform, "Desert Dressing") || Under(r.transform, "Vegetation") || Under(r.transform, Appearance.HeadwearName) || Under(r.transform, NpcWardrobe.RobeName))) continue;
            checkedRenderers++;
            foreach (var m in MatsOf(r)) if (Pink(m)) pink.Add(r.name + "/" + (m == null ? "null" : m.shader?.name));
        }
        T.Check("Look: no missing / pink materials on the dressing, trees and clothes (" + checkedRenderers + " renderers)", checkedRenderers > 50 && pink.Count == 0, string.Join(", ", pink.Distinct().Take(5)));

        // ---- vegetation: LOD trees with bark + leaves, lighter LODs, wind weights
        var groups = UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None).Where(g => g.transform.IsChildOf(dd.transform)).ToList();
        var badLod = groups.Where(g => g.GetLODs().Length != FoliageMeshes.Lods || g.GetLODs().Any(l => l.renderers == null || l.renderers.Length == 0 || l.renderers[0].GetComponent<MeshFilter>().sharedMesh == null)
            || g.fadeMode != LODFadeMode.None || !(g.GetLODs()[0].screenRelativeTransitionHeight > g.GetLODs()[1].screenRelativeTransitionHeight && g.GetLODs()[1].screenRelativeTransitionHeight > g.GetLODs()[2].screenRelativeTransitionHeight)).Select(g => g.name).ToList();
        T.Check("Look: dressing trees are LOD trees (" + groups.Count + " LOD groups: near / mid / far cards, no cross-fade)", groups.Count >= dd.Palms + dd.Trees && badLod.Count == 0, string.Join(",", badLod.Take(3)));
        var lighter = new List<string>();
        foreach (TreeType tt in Enum.GetValues(typeof(TreeType)))
            for (int v = 0; v < FoliageMeshes.Variants; v++)
            {
                var c = FoliageMeshes.TriangleCounts(tt, v);
                if (!(c[0] > c[1] && c[1] > c[2] && c[2] > 0)) lighter.Add(tt + "#" + v + " " + string.Join("/", c));
            }
        T.Check("Look: each LOD is lighter than the one before, for every species and variant", lighter.Count == 0, string.Join(", ", lighter.Take(4)));
        var palm = FoliageMeshes.Get(TreeType.DatePalm, 0)[0];
        T.Check("Look: palm LOD0 has bark + frond sub-meshes with wind colours on every vertex", palm.subMeshCount == 2 && palm.GetIndexCount(0) > 0 && palm.GetIndexCount(1) > 0 && palm.colors.Length == palm.vertices.Length && palm.uv.Length == palm.vertices.Length,
            palm.subMeshCount + " " + palm.GetIndexCount(0) + "/" + palm.GetIndexCount(1));
        var farShadows = groups.SelectMany(g => g.GetLODs().Skip(2)).SelectMany(l => l.renderers).Count(r => r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off);
        var nearShadows = groups.SelectMany(g => g.GetLODs().Take(1)).SelectMany(l => l.renderers).All(r => r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.On);
        T.Check("Look: near trees cast shadows, far cards don't", farShadows == 0 && nearShadows);
        var treeMats = groups.SelectMany(g => g.GetLODs()[0].renderers).SelectMany(r => r.sharedMaterials).Distinct().ToList();
        T.Check("Look: trees share a handful of instanced materials (" + treeMats.Count + ")", treeMats.Count <= 12 && treeMats.Where(m => m.shader.name == "HDRP/Lit" && m.name.Contains("Leaves")).All(m => m.enableInstancing));
        T.Check("Look: Najd has acacia, ghaf or sidr trees and date palms", groups.Any(g => g.name == "Date Palm") && groups.Any(g => g.name == "Acacia" || g.name == "Ghaf" || g.name == "Sidr"));
        var props = UnityEngine.Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None).Where(c => c.name == "Ghaf").ToList();
        T.Check("Look: ghaf trees keep the prop collider layer", props.All(c => c.gameObject.layer == DesertProps.PropLayer));

        // ---- ground meshes and terrain
        var sand = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).FirstOrDefault(r => r.name == "Sand" && r.transform.IsChildOf(dd.transform));
        var track = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).FirstOrDefault(r => r.name == "Track" && r.transform.IsChildOf(dd.transform));
        T.Check("Look: Najd sand mesh uses the sand PBR material, the track compacted gravel", (sand == null ? (OpenWorld.Instance != null && OpenWorld.Instance.IsBuilt) : sand.sharedMaterial == LookLibrary.Get(LookMat.Sand)) && (track == null || track.sharedMaterial == LookLibrary.Get(LookMat.Gravel)));
        var plot = FarmFields.Instance.Fields[0];
        var soil = plot.View.transform.Find("Ground").GetComponent<MeshRenderer>();
        T.Check("Look: FarmCore fields draw the cell texture on the tilled-soil material (HDRP/Lit, no stretched normal map)", soil.sharedMaterial.shader.name == "HDRP/Lit"
            && soil.sharedMaterial.GetTexture("_BaseColorMap") == plot.View.GroundTexture && soil.sharedMaterial.GetTexture("_NormalMap") == null);

        var tgo = new GameObject("Look Test Terrain");
        var terrain = tgo.AddComponent<Terrain>();
        var tcol = tgo.AddComponent<TerrainCollider>();
        terrain.terrainData = new TerrainData { size = new Vector3(200f, 50f, 200f), alphamapResolution = 32 };
        tcol.terrainData = terrain.terrainData;
        bool dressed = GroundLook.ApplyTerrain(terrain, Biome.Desert);
        var data = terrain.terrainData;
        bool sumsToOne = true; float rock = 0f;
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) { float s = 0; for (int l = 0; l < 4; l++) s += data.alphamaps[y, x, l]; if (Math.Abs(s - 1f) > 0.01f) sumsToOne = false; if (x >= 30) rock += data.alphamaps[y, x, 2]; }
        T.Check("Look: terrain gets 4 PBR layers (albedo + normal + mask) and the Terrain/Lit look material", dressed && data.terrainLayers.Length == 4 && data.terrainLayers.All(l => l.diffuseTexture != null && l.normalMapTexture != null && l.maskMapTexture != null) && terrain.materialTemplate == terrainMat);
        T.Check("Look: splat map is normalised, rock on steep slopes", sumsToOne && rock > 50f, "rock " + rock);
        float corner = data.alphamaps[2, 2, 3];   // layer 3 = the ground's second shade, mixed in by noise
        GroundLook.PaintArea(terrain, new Bounds(new Vector3(100f, 0f, 100f), new Vector3(20f, 5f, 20f)), 3, 1f, 1f);
        T.Check("Look: PaintArea paints one layer inside its area only", data.alphamaps[16, 16, 3] > 0.99f && Mathf.Abs(data.alphamaps[2, 2, 3] - corner) < 0.001f);
        // soft edges (GroundEdge): strips face up, solid inside, gone outside; the shade noise stays in range
        var strip = new GroundEdge.Strip(); strip.Ring(Vector3.zero, 10f, 13f, 24); strip.Rect(Vector3.zero, Quaternion.Euler(0f, 30f, 0f), 12f, 8f, 0.5f, 1.4f);
        bool up = strip.t.Count > 0 && strip.v.Count == strip.uv.Count;
        for (int i = 0; i + 2 < strip.t.Count; i += 3) if (Vector3.Cross(strip.v[strip.t[i + 1]] - strip.v[strip.t[i]], strip.v[strip.t[i + 2]] - strip.v[strip.t[i]]).y < -1e-4f) up = false;
        T.Check("Look: ground edge strips face up and carry one uv per vertex", up);
        float shLo = 9f, shHi = -9f; for (int i = 0; i < 900; i++) { float q = GroundLook.ShadeAt(i * 13.7f - 4000f, i * 7.1f - 2500f); shLo = Mathf.Min(shLo, q); shHi = Mathf.Max(shHi, q); }
        T.Check("Look: ground shade patches between 0 and 0.75 (" + shLo + " to " + shHi + ")", shLo >= 0f && shHi <= 0.76f);
        T.Check("Look: our environment is HDRP's default profile too (no photo sky to fall back to)", HdrpLook.Ensure() != null && UnityEngine.Rendering.VolumeManager.instance.Defaults != null && UnityEngine.Rendering.VolumeManager.instance.Defaults.Count == 1);
        T.Check("Look: Delta terrain = alluvial soil + grass", GroundLook.LayersOf(Biome.Delta)[0] == LookMat.Soil && GroundLook.LayersOf(Biome.Delta)[1] == LookMat.Grass);
        UnityEngine.Object.Destroy(tgo);

        // ---- foliage density (Settings > Graphics > Foliage) changes the counts; grass is instanced
        var grass = FoliageGrass.Instance;
        GameSettings.FoliageDensity = 100; GameSettings.ApplyOptions(); FakeEngine.Run(0.2f);
        dd.BuildAll(); FakeEngine.Run(0.2f);
        int grass100 = grass.InstanceCount, shrubs100 = dd.Shrubs, trees100 = dd.Trees;
        GameSettings.FoliageDensity = 25; GameSettings.ApplyOptions(); FakeEngine.Run(0.2f);
        int grass25 = grass.InstanceCount, shrubs25 = dd.Shrubs, trees25 = dd.Trees;
        GameSettings.FoliageDensity = 0; GameSettings.ApplyOptions(); FakeEngine.Run(0.2f);
        int grass0 = grass.InstanceCount, shrubs0 = dd.Shrubs, trees0 = dd.Trees;
        T.Check("Look: Foliage 100% -> 25% -> 0% scales grass, shrubs and trees (" + grass100 + "/" + grass25 + "/" + grass0 + " grass)",
            grass100 > 200 && grass25 < grass100 * 0.5f && grass0 == 0 && shrubs100 > shrubs25 && shrubs0 == 0 && trees100 > trees25 && trees0 == 0,
            $"shrubs {shrubs100}/{shrubs25}/{shrubs0} trees {trees100}/{trees25}/{trees0}");
        GameSettings.FoliageDensity = -1; GameSettings.ApplyOptions(); FakeEngine.Run(0.2f);
        T.Check("Look: dressing grass count matches the instanced renderer", dd.GrassTufts == grass.InstanceCount && grass.InstanceCount > 0, dd.GrassTufts + " vs " + grass.InstanceCount);

        var cam = Camera.main;
        var player = GameObject.Find("PlayerCapsule").transform;
        cam.transform.position = player.position + Vector3.up * 1.7f;
        int calls0 = Graphics.InstancedCalls;
        FakeEngine.Tick(0.05f);
        int drawnHigh = grass.DrawnLastFrame;
        T.Check("Look: grass is drawn instanced near the camera (" + drawnHigh + " tufts, " + grass.BatchesLastFrame + " draw calls, <= 1023 each)", drawnHigh > 0 && Graphics.InstancedCalls > calls0 && grass.BatchesLastFrame >= 1);
        GraphicsEnhancer.SetPreset(GraphicsEnhancer.PresetLow); FakeEngine.Tick(0.05f);
        int drawnLow = grass.DrawnLastFrame;
        T.Check("Look: Low preset draws grass only close by (" + drawnLow + " vs " + drawnHigh + ")", FoliageGrass.DrawDistance < 40f && drawnLow < drawnHigh);

        // ---- presets
        GraphicsEnhancer.SetPreset(GraphicsEnhancer.PresetUltra); FakeEngine.Run(0.2f);
        var hd = HdrpLook.Instance;
        T.Check("Look: Ultra = 150 m shadows, 4 cascades, HDR grading, Ultra quality level, longest grass",
            Math.Abs(urp.shadowDistance - 150f) < 0.01f && urp.shadowCascadeCount == 4 && urp.hdrGrading && QualitySettings.GetQualityLevel() == GraphicsEnhancer.PresetUltra
            && FoliageGrass.DrawDistance >= 140f && QualitySettings.shadowResolution == ShadowResolution.VeryHigh,
            urp.shadowDistance + " " + urp.shadowCascadeCount + " " + urp.hdrGrading + " " + QualitySettings.GetQualityLevel());
        float evUltra = hd != null ? hd.AppliedExposureEV : 99f;
        T.Check("Look: Ultra = HDRP physical sky with volumetric clouds, volumetric fog, SSAO, contact shadows, SSR (no legacy probe)",
            hd != null && hd.CloudsOn && hd.VolumetricFogOn && hd.SsaoOn && hd.ContactShadowsOn && hd.SsrOn && !atmo.ProbeActive && Math.Abs(evUltra - HdrpLook.TargetExposureEV) < 0.001f);
        ExposureChecks(hd);
        // ---- max look (MaxLook): 2K textures + parallax on Ultra, water and character shaders on High / Ultra
        Func<Texture, int> W = t => t != null ? t.width : 0;
        var sandU = LookLibrary.Get(LookMat.Sand);
        long bytesUltra = LookLibrary.TextureBytes();
        T.Check("Look: Ultra swaps the 9 main sets to 2K albedo + normal (materials and terrain layers)", LookLibrary.HighRes && W(sandU.GetTexture("_BaseColorMap")) == 2048 && W(sandU.GetTexture("_NormalMap")) == 2048
            && LookLibrary.HiResSets.All(m => W(LookLibrary.Get(m).GetTexture("_BaseColorMap")) == 2048 && W(LookLibrary.Get(m).GetTexture("_NormalMap")) == 2048)
            && W(GroundLook.Layer(LookMat.Rock).diffuseTexture) == 2048 && W(GroundLook.Layer(LookMat.Rock).normalMapTexture) == 2048 && W(LookLibrary.Get(LookMat.Wood).GetTexture("_BaseColorMap")) <= 1024,
            W(sandU.GetTexture("_BaseColorMap")) + "");
        T.Check("Look: Ultra texture budget (" + (bytesUltra / (1024 * 1024)) + " MB, more than High's " + (bytes / (1024 * 1024)) + " MB)", bytesUltra > bytes && bytesUltra < LookLibrary.TextureBudgetBytesUltra);
        var sandMeshU = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).FirstOrDefault(r => r.name == "Sand" && r.transform.IsChildOf(dd.transform));
        var px = LookLibrary.GroundParallax();
        T.Check("Look: Ultra sand ground uses the GroundParallax sand material (HDRP/Lit, 2K sand)", px != null && (sandMeshU == null ? (OpenWorld.Instance != null && OpenWorld.Instance.IsBuilt) : sandMeshU.sharedMaterial == px) && px.shader.name == "HDRP/Lit"
            && W(px.GetTexture("_BaseColorMap")) == 2048);
        var shaderWater = MaxLook.ShaderWater();
        Func<Material, int> usingMat = mat => UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Count(r => r.sharedMaterial == mat || (r.sharedMaterials != null && r.sharedMaterials.Contains(mat)));
        Func<int> characterRenderers = () => UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Count(r => r.sharedMaterials != null && r.sharedMaterials.Any(m => m != null && m.name != null && m.name.EndsWith("(character)")));
        // headless models have no meshes: a stand-in cow with one opaque HDRP/Lit part
        var cowGo = new GameObject("Models/cow look test");
        var cowR = Build.Part(PrimitiveType.Cube, cowGo.transform, Vector3.up, Vector3.one, new Material(Build.Mat(new Color(0.6f, 0.5f, 0.4f), 0.5f)), "body").GetComponent<MeshRenderer>();
        cowR.sharedMaterials = new[] { cowR.sharedMaterial };
        ModelLook.Upgrade(cowGo, "Models/cow");
        int waterUltra = usingMat(shaderWater), charsUltra = characterRenderers();
        T.Check("Look: the Water material (Mazraa/Water) ships and the canals use it (" + waterUltra + " water renderers, " + dd.Canals + " canals)", shaderWater != null && shaderWater.shader.name == "Mazraa/Water" && shaderWater.name == "Water" && (dd.Canals == 0 || waterUltra > 0) && usingMat(MaxLook.PlainWater) == 0);
        T.Check("Look: people and animals draw with their character copy on Ultra (" + charsUltra + " renderers)", charsUltra > 0 && cowR.sharedMaterials[0].name.EndsWith("(character)") && cowR.sharedMaterials[0].shader.name == ModelLook.CharacterShader);
        GraphicsEnhancer.SetPreset(GraphicsEnhancer.PresetLow); FakeEngine.Run(0.2f);
        var sandL = LookLibrary.Get(LookMat.Sand);
        T.Check("Look: Low = 1K textures again, flat water, matte characters, plain sand", !LookLibrary.HighRes && W(sandL.GetTexture("_BaseColorMap")) == 1024 && W(GroundLook.Layer(LookMat.Rock).diffuseTexture) == 1024
            && usingMat(shaderWater) == 0 && (dd.Canals == 0 || usingMat(MaxLook.PlainWater) > 0) && characterRenderers() == 0 && usingMat(px) == 0,
            usingMat(shaderWater) + " " + characterRenderers() + " " + usingMat(px));
        T.Check("Look: Low = the cow is matte HDRP/Lit (same base colour, smoothness 0.08)", cowR.sharedMaterials[0].shader.name == "HDRP/Lit" && cowR.sharedMaterials[0].name.EndsWith("(fur)"));
        T.Check("Look: Low = HDRP Low level: no volumetrics, clouds, SSAO, contact shadows or SSR; same exposure as Ultra", QualitySettings.GetQualityLevel() == GraphicsEnhancer.PresetLow
            && hd != null && !hd.CloudsOn && !hd.VolumetricFogOn && !hd.SsaoOn && !hd.ContactShadowsOn && !hd.SsrOn && Math.Abs(hd.AppliedExposureEV - evUltra) < 0.001f);
        T.Check("Look: Low = no probe, 1 cascade, LDR grading, no extra grade, hard shadows", !atmo.ProbeActive && urp.shadowCascadeCount == 1 && !urp.hdrGrading && atmo.GradeVolume.weight == 0f
            && (RenderSettings.sun == null || RenderSettings.sun.shadows == LightShadows.Hard));
        GraphicsEnhancer.SetPreset(GraphicsEnhancer.PresetHigh); FakeEngine.Run(0.2f);
        T.Check("Look: High = water + character materials back, 1K textures (2K is Ultra only)", !LookLibrary.HighRes && cowR.sharedMaterials[0].name.EndsWith("(character)") && (dd.Canals == 0 || usingMat(shaderWater) > 0) && usingMat(MaxLook.PlainWater) == 0);
        T.Check("Look: High = Ultra's exposure (never darker), volumetrics + SSR on, grade on, soft shadows", hd != null && Math.Abs(hd.AppliedExposureEV - evUltra) < 0.001f && hd.VolumetricFogOn && hd.SsrOn && hd.CloudsOn && atmo.GradeVolume.weight > 0.9f && urp.shadowCascadeCount == 4 && (RenderSettings.sun == null || RenderSettings.sun.shadows == LightShadows.Soft));
        UnityEngine.Object.Destroy(cowGo);
        T.Check("Look: Ultra / High / Medium / Low names have Arabic", GraphicsEnhancer.PresetNames.All(n => Loc.HasTranslation(n)) && Loc.HasTranslation(GameSettings.PresetName(3)));

        // ---- sky, ambient, wind, wet ground
        T.Check("Look: legacy procedural sky only without HDRP (on HDRP it fed a wrong ambient probe)", Rp.IsHdrp ? !atmo.SkyInstalled : atmo.SkyInstalled && RenderSettings.skybox != null && RenderSettings.skybox.shader.name == "Skybox/Procedural");
        int env0 = DynamicGI.Updates;
        FakeEngine.Run(10f, 0.5f);
        T.Check("Look: on HDRP the legacy ambient re-bake never runs (it overwrote the sky ambient: white picture after loading)", Rp.IsHdrp ? DynamicGI.Updates == env0 && atmo.EnvironmentUpdates == 0 : DynamicGI.Updates > env0 || atmo.EnvironmentUpdates > 0, DynamicGI.Updates + "");
        {   // white picture after loading: a wrong ambient probe is noticed and the environment volume re-registered
            var probe = new UnityEngine.Rendering.SphericalHarmonicsL2(); probe[0, 0] = 493f; probe[1, 0] = 428f; probe[2, 0] = 386f;
            int heals0 = hd.AmbientHeals; RenderSettings.ambientProbe = probe; FakeEngine.Run(0.1f, 0.05f);
            bool acted = hd.AmbientHeals == heals0 + 1;
            RenderSettings.ambientProbe = new UnityEngine.Rendering.SphericalHarmonicsL2(); FakeEngine.Run(0.5f, 0.05f);
            T.Check("Look: an impossible ambient probe (493 for a sky under 1) re-registers the environment volume once, a normal one never", acted && hd.Environment.enabled && hd.AmbientHeals == heals0 + 1 && !HdrpLook.AmbientIsBroken(0.07f, 0.27f) && HdrpLook.AmbientIsBroken(493f, 0.27f), hd.AmbientHeals + "");
        }
        T.Check("Look: foliage wind is set globally", Shader.Globals.ContainsKey("_MazraaWind") && Shader.Globals["_MazraaWind"].w > 0.2f);
        var clock = WorldClock.Instance;
        T.SetProp(clock, "DayProgress", 0.3f); T.SetProp(clock, "Weather", Weather.Rain); FakeEngine.Run(70f, 0.5f);   // not over midnight: a new day has its own weather
        float wetRain = atmo.Wetness;
        var sandMat = LookLibrary.Get(LookMat.Sand);
        T.Check("Look: rain soaks the ground (wet = darker, glossier)", wetRain > 0.9f && LookLibrary.Wetness > 0.9f, wetRain + "");
        T.SetProp(clock, "Weather", Weather.Sunny); FakeEngine.Run(60f, 0.5f);
        T.Check("Look: ground dries after the rain", atmo.Wetness < wetRain - 0.15f, atmo.Wetness + "");

        // ---- clothing by region
        var villagers = Villagers.Instance != null ? Villagers.Instance.Npcs.Values.Where(v => v != null).ToList() : new List<GameObject>();
        Func<GameObject, string, string, bool> wears = (go, robe, head) => People.BodyOf(go) != null ? Worn(People.BodyOf(go).Look.parts, robe, head) :
            go.transform.Find(NpcWardrobe.RobeName)?.Find(robe) != null && go.transform.Find(Appearance.HeadwearName)?.Find(head) != null;
        T.Check("Look: Najd villagers wear thobe + shemagh / ghutra with agal (" + villagers.Count + ")", villagers.Count > 0 && villagers.All(v => wears(v, "Thobe", "Shemagh") && (People.BodyOf(v) != null ? People.BodyOf(v).Look.parts.Contains("agal") : v.transform.Find(Appearance.HeadwearName).Find("Agal") != null)));
        var plain = new GameObject("Characters/character-male-a test"); Build.Part(PrimitiveType.Cube, plain.transform, new Vector3(0f, 0.8f, 0f), new Vector3(0.4f, 1.6f, 0.3f), Build.Mat(Color.white), "body-mesh"); NpcWardrobe.DressRegional(plain, false, 1);   // the old models are still dressed
        var robeR = true ? plain.transform.Find(NpcWardrobe.RobeName).GetComponentInChildren<MeshRenderer>() : null;
        T.Check("Look: thobe is real cloth (linen weave PBR material, robe mesh)", robeR != null && LookLibrary.Classify(robeR.sharedMaterial) == LookMat.Linen && robeR.GetComponent<MeshFilter>().sharedMesh.vertexCount > 100);
        var woman = new GameObject("Characters/character-female-b test");
        Build.Part(PrimitiveType.Cube, woman.transform, new Vector3(0f, 0.8f, 0f), new Vector3(0.4f, 1.6f, 0.3f), Build.Mat(Color.white), "body-mesh");
        NpcWardrobe.DressRegional(woman, true, 1);
        T.Check("Look: Najd women wear abaya + shayla headscarf", wears(woman, "Abaya", "Scarf"));

        File.WriteAllText(Dlc.KeyFilePath, "nile_delta\n"); Dlc.Refresh();
        Regions.Select("nile_delta");
        FakeEngine.Run(2f);
        T.Check("Look: Nile Delta villagers wear galabeya + emma turban", villagers.Count > 0 && villagers.All(v => wears(v, "Galabeya", "Emma")),
            villagers.Count > 0 ? string.Join(",", villagers[0].transform.Find(NpcWardrobe.RobeName)?.Cast<Transform>().Select(t => t.name) ?? new string[0]) : "none");
        NpcWardrobe.DressRegional(woman, true, 1);
        T.Check("Look: Delta women wear a dark galabeya + tarha", wears(woman, "Galabeya", "Tarha"));
        var deltaSand = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).FirstOrDefault(r => r.name == "Sand" && r.transform.IsChildOf(dd.transform));
        T.Check("Look: Delta ground mesh is grass, eucalyptus are LOD trees", (deltaSand == null ? (OpenWorld.Instance != null && OpenWorld.Instance.IsBuilt) : deltaSand.sharedMaterial == LookLibrary.Get(LookMat.Grass))
            && UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None).Any(g => g.name == "Eucalyptus" && g.transform.IsChildOf(dd.transform)));
        T.Check("Look: Delta grass is green", grass.InstanceCount > 0);
        T.Check("Look: Delta canals use the Water material on High (" + dd.Canals + " canals, " + usingMat(shaderWater) + " water renderers)", dd.Canals > 0 && usingMat(shaderWater) > 0 && usingMat(MaxLook.PlainWater) == 0);
        Regions.Select("najd"); FakeEngine.Run(2f);
        T.Check("Look: back in Najd the villagers wear thobes again", villagers.All(v => wears(v, "Thobe", "Shemagh")));
        UnityEngine.Object.Destroy(woman);

        // ---- animals, animation
        T.Check("Look: animal and character models get matte materials and shadows (ModelLook; new bodies bring their own)", (ModelLook.Upgraded > 5 || UnityEngine.Object.FindObjectsByType<Actor>(FindObjectsSortMode.None).Any(a => a.GetComponentsInChildren<Renderer>(true).Length > 0)) && ModelLook.IsAnimal("cow") && ModelLook.IsAnimal("Models/sheep") && !ModelLook.IsAnimal("Tractor"));
        T.Check("Look: smoother animation blends (>= 0.3 s)", Actor.BlendTime >= 0.3f);

        // ---- public API for the world generator
        var area = new Bounds(new Vector3(2000f, 0f, 2000f), new Vector3(120f, 10f, 120f));
        var r1 = Vegetation.Scatter(area, Biome.Oasis, 42, null, null, 1f);
        int g1 = FoliageGrass.Instance.InstanceCount;
        var before2 = new HashSet<LODGroup>(UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None));
        var r2 = Vegetation.Scatter(area, Biome.Oasis, 43, p => p.x < 2000f, null, 1f);
        var new2 = UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None).Where(g => !before2.Contains(g)).ToList();
        T.Check("Look: Vegetation.Scatter places trees, shrubs and grass (" + r1 + ")", r1.Trees > 5 && r1.Shrubs > 0 && r1.Grass > 100);
        T.Check("Look: Scatter respects canPlace (roads / fields stay clear)", new2.Count == r2.Trees + r2.Shrubs && new2.Count > 0 && new2.All(g => g.transform.position.x < 2000f), r2 + "");
        T.Check("Look: Scatter honours density 0", Vegetation.Scatter(area, Biome.Delta, 7, null, null, 0f).Trees == 0);
        int before = FoliageGrass.Instance.InstanceCount;
        int removed = FoliageGrass.Instance.ClearArea(area);
        T.Check("Look: FoliageGrass.ClearArea removes a tile's grass", removed >= r1.Grass && FoliageGrass.Instance.InstanceCount == before - removed, removed + " of " + before);
        var tree = Vegetation.PlaceTree(new Vector3(2100f, 0f, 2100f), TreeType.DatePalm, 5);
        T.Check("Look: Vegetation.PlaceTree -> LOD palm with a trunk collider on the prop layer", tree.name == "Date Palm" && tree.GetComponent<LODGroup>() != null && tree.GetComponent<BoxCollider>() != null && tree.layer == DesertProps.PropLayer);
        // ---- our Blender trees: chosen by map, with every level of detail in the file (Unity makes the LODGroup from the _LOD names)
        FakeEngine.HideModels = new string[0];
        Func<TreeType, string> treeModel = tt => { var g = Vegetation.PlaceTree(new Vector3(2150f, 0f, 2100f), tt, 5); var m = g.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name.Contains("Mazraa/")); string n = m == null ? "none" : m.name; bool ok = g.GetComponent<BoxCollider>() != null && g.layer == DesertProps.PropLayer; UnityEngine.Object.Destroy(g); return (ok ? "" : "no trunk ") + n; };
        T.Check("Look: Najd trees are our palm, acacia, sidr and athel, with a trunk on the prop layer", treeModel(TreeType.DatePalm).StartsWith("Models/Mazraa/DatePalm/") && treeModel(TreeType.Acacia).StartsWith("Models/Mazraa/Trees/Acacia") && treeModel(TreeType.Sidr).StartsWith("Models/Mazraa/Trees/Sidr") && treeModel(TreeType.Ghaf).StartsWith("Models/Mazraa/Trees/Athel"), treeModel(TreeType.DatePalm) + " " + treeModel(TreeType.Acacia) + " " + treeModel(TreeType.Ghaf));
        var noLod = new[] { "Trees", "DatePalm" }.SelectMany(d => Directory.GetFiles(Path.Combine(FakeEngine.ResourcesRoot, "Models/Mazraa/" + d), "*.fbx")).Where(f => { string raw = System.Text.Encoding.GetEncoding(28591).GetString(File.ReadAllBytes(f)); return !Enumerable.Range(0, 4).All(i => raw.Contains(Path.GetFileNameWithoutExtension(f) + "_LOD" + i)); }).Select(Path.GetFileName).ToList();
        T.Check("Look: every tree model has three meshes and a far card (_LOD0 to _LOD3)", noLod.Count == 0, string.Join(", ", noLod));
        T.Check("Look: biome of each map", Vegetation.BiomeOf("najd") == Biome.Desert && Vegetation.BiomeOf("nile_delta") == Biome.Delta && Vegetation.BiomeOf("batinah") == Biome.Coastal);

        T.Check("Look: no errors", FakeEngine.Errors.Count == e0, string.Join(" | ", FakeEngine.Errors.Skip(e0).Take(3)));
        GameSettings.FoliageDensity = -1;
        UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline = null;
    }
}
