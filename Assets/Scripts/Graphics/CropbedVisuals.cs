using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The plants of the greenhouse beds: every bed carries its own crop (crop_profiles.json, the name in its prompt) in even
/// rows, at the stage of its growth (seedling, young, grown, ripe). An untuned (dead) bed shows the same crop withered;
/// a bed without a crop stays bare soil. Works next to Cropbed without changing it.
/// </summary>
[MazraaSystem(60)]
public class CropbedVisuals : MonoBehaviour
{
    private struct Look { public string model; public float gap, row; public Look(string m, float g, float r) { model = m; gap = g; row = r; } }
    // our own plants (Tools/blender/build_bedcrops.py), distance in the row and half the distance between the two rows, metres
    private static readonly Dictionary<string, Look> own = new Dictionary<string, Look>
    {
        { "cucumber", new Look("Cucumber", 0.65f, 0.24f) },
        { "pepper", new Look("Pepper", 0.62f, 0.24f) }, { "eggplant", new Look("Eggplant", 0.75f, 0.24f) }, { "beans", new Look("Beans", 0.5f, 0.24f) },
        { "strawberry", new Look("Strawberry", 0.52f, 0.25f) }, { "melon", new Look("Cantaloupe", 0.95f, 0f) }, { "lettuce", new Look("Lettuce", 0.42f, 0.24f) },
    };
    private static readonly Look other = new Look(null, 0.7f, 0.22f);     // tomato: our model of the fields
    private const int Withered = 4;

    private class Bed { public Cropbed bed; public Transform root; public int shown = -1; public string crop; public int plants; }
    private readonly List<Bed> beds = new List<Bed>();
    private float timer;

    private void Start() => Invoke(nameof(Collect), 0.5f);

    private void Collect()
    {
        foreach (var b in beds) if (b.root != null) Destroy(b.root.gameObject);
        beds.Clear();
        foreach (var cb in FindObjectsByType<Cropbed>(FindObjectsSortMode.None)) beds.Add(new Bed { bed = cb });
        Refresh();
    }

    private void Update()
    {
        timer -= Time.deltaTime;
        if (timer > 0f) return;
        timer = 0.5f;
        Refresh();
    }

    private void Refresh()
    {
        foreach (var b in beds)
        {
            if (b.bed == null) continue;
            string crop = b.bed.Crop != null ? b.bed.Crop.id : null;
            int stage = b.bed.IsActive ? CropVisuals.StageIndex(b.bed.Growth) : Withered;
            if (stage != b.shown || crop != b.crop) Plant(b, crop, stage);
        }
    }

    /// <summary>Path under Resources/Models of the plant a bed with this crop shows at stage 0..3; null = no model of this crop.</summary>
    public static string ModelOf(string cropId, int stage)
    {
        if (string.IsNullOrEmpty(cropId)) return null;
        if (own.TryGetValue(cropId, out var l)) return MazraaModels.Root + "BedCrops/" + l.model + "_" + (Mathf.Clamp(stage, 0, 3) + 1);
        return CropVisuals.HasModels(cropId) ? CropVisuals.Get(cropId, stage / 3f) : null;
    }

    private void Plant(Bed b, string crop, int stage)
    {
        if (b.root != null) Destroy(b.root.gameObject);
        b.root = null; b.shown = stage; b.crop = crop; b.plants = 0;
        int s = stage == Withered ? 1 : stage; string path = ModelOf(crop, s);
        if (path == null) return;
        // the bed's soil, in metres; the house stands square to the world, so its box is the bed's box
        Vector3 at = b.bed.transform.position; float length = 8.4f;
        if (b.bed.meshRenderer != null)
        {
            Bounds soil = b.bed.meshRenderer.bounds; float l = Mathf.Max(soil.size.x, soil.size.z);
            if (l > 1f) { at = new Vector3(soil.center.x, soil.max.y - 0.03f, soil.center.z); length = l - 0.4f; }
        }
        b.root = new GameObject("Plants " + crop).transform; b.root.SetParent(b.bed.transform, false);
        Vector3 k = b.bed.transform.lossyScale; b.root.localScale = new Vector3(1f / Safe(k.x), 1f / Safe(k.y), 1f / Safe(k.z)); b.root.position = at;
        Look look = own.TryGetValue(crop, out var o) ? o : other; int n = Mathf.Max(1, Mathf.FloorToInt(length / look.gap)); var rnd = new System.Random(crop.Length * 31 + b.bed.name.Length);
        for (int row = 0; row < (look.row > 0f ? 2 : 1); row++)
            for (int i = 0; i < n; i++)
            {
                var spot = new GameObject("Plant").transform; spot.SetParent(b.root, false);
                float x = look.row > 0f ? (row == 0 ? -look.row : look.row) : 0f, z = (i + 0.5f + (row == 0 ? -0.2f : 0.2f)) * length / n - length * 0.5f;
                spot.localPosition = new Vector3(x, 0f, z); spot.localRotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f); spot.localScale = Vector3.one * (0.9f + 0.2f * (float)rnd.NextDouble());
                var go = look.model != null ? Build.TryModel(path, spot) : CropVisuals.Spawn(crop, s / 3f, spot, 0.5f, 0.75f);
                b.plants++;
                if (go != null && stage == Withered) Dry(go);
            }
    }

    private static readonly Dictionary<Material, Material> dry = new Dictionary<Material, Material>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => dry.Clear();
    private static void Dry(GameObject go)
    {
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
        {
            var ms = r.sharedMaterials; if (ms == null) continue;
            for (int i = 0; i < ms.Length; i++)
            {
                if (ms[i] == null) continue;
                if (!dry.TryGetValue(ms[i], out var d) || d == null) { d = new Material(ms[i]) { name = ms[i].name + " (dry)" }; Color c = Rp.GetColor(d); Rp.SetColor(d, new Color(Mathf.Min(1f, c.r * 1.5f), c.g * 0.62f, c.b * 0.45f, c.a)); dry[ms[i]] = d; }
                ms[i] = d;
            }
            r.sharedMaterials = ms;
        }
    }

    private static float Safe(float v) => Mathf.Abs(v) < 1e-4f ? 1f : v;

    private Bed Find(Cropbed bed) { foreach (var b in beds) if (b.bed == bed) return b; return null; }
    /// <summary>Stage shown for a bed (0..3, 4 = withered), or -1 if the bed is not known. For tests/debug.</summary>
    public int StageOf(Cropbed bed) { var b = Find(bed); return b == null ? -1 : b.shown; }
    /// <summary>Crop whose plants stand on the bed (null = bare soil), and how many.</summary>
    public string CropOn(Cropbed bed, out int plants) { var b = Find(bed); plants = b == null ? 0 : b.plants; return plants > 0 ? b.crop : null; }
}
