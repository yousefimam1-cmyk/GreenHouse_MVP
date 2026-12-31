using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What you see of a greenhouse's water: tank with its level tube, pump, filter and fertiliser drum along the wall, the panel with a
/// lamp for each bed, the main pipe under the walk, at the head of every bed a valve and a moisture gauge, two drip lines with a
/// dripper at each plant, mist nozzles when bought. Water drips, runs into the tank and darkens the soil. Laid along the real
/// beds of the scene (GreenhouseHouse stands round them), so both houses and both maps have the same.
/// </summary>
public class GreenhouseWaterView : MonoBehaviour
{
    public const float WallX = GreenhouseHouse.HalfWidth - 0.1f, UnitZ = -5.9f, PanelZ = -4.95f, PanelY = 1.42f, LineH = 0.16f, DripStep = 0.3f;
    private const float FxRange = 26f;

    private class BedView { public Transform handle, pointer; public MeshRenderer[] soil; public List<Vector3> drips = new List<Vector3>(); public List<Vector3> mist = new List<Vector3>(); public MeshRenderer lamp; public float shownWet = -1f, angle; public Vector3 head; public Transform dropsA, dropsB; }
    private readonly List<BedView> beds = new List<BedView>();
    private GreenhouseManager house; private GreenhouseWater water; private Transform root, level, mistRoot; private bool built; private float wait = 0.6f;
    private Vector3 inlet, neck; private GameObject stream; private TMPro.TextMeshPro screen; private float nextText; private MeshRenderer clogLamp; private Transform feedBar;
    private static readonly Color Drop = new Color(0.72f, 0.88f, 1f, 0.75f);
    public static readonly List<GreenhouseWaterView> All = new List<GreenhouseWaterView>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => All.Clear();

    public Vector3 PumpAt => root != null ? root.TransformPoint(new Vector3(WallX - 0.45f, 0.4f, UnitZ - 0.6f)) : transform.position;
    public bool PumpOn => water != null && water.Sim.Pumping;
    /// <summary>Where water is heard now: the running tank inlet or the nearest open bed.</summary>
    public bool WaterNear(Vector3 ear, out Vector3 at)
    {
        at = PumpAt; if (water == null || !built) return false; bool any = false; float best = float.MaxValue;
        if (Running) { at = root.TransformPoint(neck); best = (at - ear).sqrMagnitude; any = true; }
        if (water.Sim.Pumping) for (int i = 0; i < beds.Count; i++) if (water.Sim.beds[i].open) { Vector3 p = root.TransformPoint(beds[i].head + Vector3.forward * 2f); float d = (p - ear).sqrMagnitude; if (d < best) { best = d; at = p; any = true; } }
        return any;
    }
    private bool Running => water.Sim.filling && water.Sim.tank < WaterSim.TankM3 && filled > 0f;
    private float filled, lastTank;
    public int Drippers { get { int n = 0; foreach (var b in beds) n += b.drips.Count; return n; } }

    private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    private void OnDisable() { All.Remove(this); }

    private void Update()
    {
        if (!built) { wait -= Time.deltaTime; if (wait <= 0f) Raise(); return; }
        float dt = Time.deltaTime; var s = water.Sim;
        if (s.tank > lastTank + 1e-5f) filled = 0.6f; else filled -= dt; lastTank = s.tank;
        var cam = FoliageGrass.ViewCamera(); Vector3 eye = cam != null ? cam.transform.position : root.position; float near = (eye - root.position).sqrMagnitude; if (near > 60f * 60f) return;
        float fill = Mathf.Clamp01(s.tank / WaterSim.TankM3); level.localScale = new Vector3(0.05f, Mathf.Max(0.001f, fill * 0.62f), 0.05f); level.localPosition = new Vector3(level.localPosition.x, 0.2f + fill * 0.62f, level.localPosition.z);
        if (mistRoot != null && mistRoot.gameObject.activeSelf != s.hasMist) mistRoot.gameObject.SetActive(s.hasMist);
        for (int i = 0; i < beds.Count && i < s.beds.Length; i++) { Show(beds[i], s.beds[i], dt); Drops(beds[i], s.beds[i].open && s.Pumping && near < FxRange * FxRange, s.Rate, i); }
        bool pours = Running; if (stream.activeSelf != pours) stream.SetActive(pours);
        if (pours) { float low = Mathf.Lerp(0.15f, 1.5f, fill), high = inlet.y; stream.transform.localPosition = new Vector3(neck.x, (low + high) * 0.5f, neck.z); float w = 0.034f + 0.005f * Mathf.Sin(Time.time * 31f); stream.transform.localScale = new Vector3(w, (high - low) * 0.5f, w); }
        if (Time.time >= nextText || Time.time < nextText - 2f) { nextText = Time.time + 0.5f; Readout(s, fill); }
        if (near < FxRange * FxRange) Fx(s, dt);
    }

    // drops that hang, let go and fall from every other dripper in turn (one mesh for each half of a bed)
    private static void Drops(BedView v, bool on, float rate, int i)
    {
        for (int k = 0; k < 2; k++)
        {
            var d = k == 0 ? v.dropsA : v.dropsB; if (d == null) continue; if (d.gameObject.activeSelf != on) d.gameObject.SetActive(on); if (!on) continue;
            float t = Mathf.Repeat(Time.time * (0.5f + 0.9f * rate) + k * 0.5f + i * 0.23f, 1f), fall = t < 0.35f ? 0f : (t - 0.35f) / 0.65f; d.localPosition = Vector3.down * (fall * fall * (LineH - 0.05f));
        }
    }

    // the panel's screen: percent and state of every bed, the tank and the pump
    private void Readout(WaterSim s, float fill)
    {
        if (screen == null) return; var sb = new System.Text.StringBuilder(); System.Func<string, Color, string> C = (x, c) => "<color=#" + ColorUtility.ToHtmlStringRGB(Color.Lerp(c, Color.white, 0.25f)) + ">" + x + "</color>";
        for (int i = 0; i < s.beds.Length; i++) sb.Append(i + 1).Append("  ").Append(C(Mathf.RoundToInt(s.beds[i].moist * 100f) + "%", BandColor(WaterSim.Band(s.beds[i].moist)))).Append(s.beds[i].open ? C("  >>", BandColor(3)) : "    ").Append(i % 2 == 0 ? "     " : "\n");
        sb.Append(C(new string('|', Mathf.RoundToInt(fill * 20f)), BandColor(3))).Append("<alpha=#40>").Append(new string('|', 20 - Mathf.RoundToInt(fill * 20f))).Append("<alpha=#FF>  ").Append(s.tank.ToString("0.0")).Append(" m\u00B3"); string text = sb.ToString(); if (screen.text != text) screen.text = text;
        clogLamp.sharedMaterial = Lamp(s.clog > 0.6f ? 0 : s.clog > 0.35f ? 1 : 2); feedBar.localScale = new Vector3(0.03f, Mathf.Max(0.002f, 0.4f * Mathf.Clamp01(s.feed)), 0.01f); feedBar.localPosition = new Vector3(feedBar.localPosition.x, -0.28f + 0.2f * Mathf.Clamp01(s.feed), feedBar.localPosition.z);
    }

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Smooth = Shader.PropertyToID("_Smoothness");
    private static MaterialPropertyBlock block;
    private void Show(BedView v, WaterSim.Bed b, float dt)
    {
        v.angle = Mathf.MoveTowards(v.angle, b.open ? 0f : 90f, dt * 240f); v.handle.localRotation = Quaternion.Euler(0f, 0f, v.angle);
        v.pointer.localPosition = new Vector3(v.pointer.localPosition.x, 0.5f * Mathf.Clamp01(b.moist), v.pointer.localPosition.z);
        if (Mathf.Abs(b.moist - v.shownWet) < 0.015f) return; v.shownWet = b.moist;
        v.lamp.sharedMaterial = Lamp(WaterSim.Band(b.moist));
        if (block == null) block = new MaterialPropertyBlock();
        float wet = Mathf.Clamp01(b.moist * 1.15f);
        foreach (var r in v.soil)
        {
            if (r == null || r.sharedMaterial == null) continue; Color c = Rp.GetColor(r.sharedMaterial); Color k = Color.Lerp(new Color(1.9f, 2.25f, 2.1f), new Color(0.75f, 0.7f, 0.66f), Mathf.Sqrt(wet));   // the soil picture is of wet dark earth: dry is made pale
            r.GetPropertyBlock(block); block.SetColor(BaseColor, new Color(c.r * k.r, c.g * k.g, c.b * k.b, c.a)); block.SetFloat(Smooth, Mathf.Lerp(0.03f, 0.48f, wet * wet)); r.SetPropertyBlock(block);
        }
    }

    public static Color BandColor(int band) => band == 0 ? new Color(0.78f, 0.2f, 0.12f) : band == 1 ? new Color(0.92f, 0.66f, 0.12f) : band == 2 ? new Color(0.2f, 0.68f, 0.28f) : new Color(0.16f, 0.42f, 0.86f);
    private static Material Lamp(int band) { Color c = BandColor(band); return Build.Mat(c, 0.6f, 0f, c * 1.6f); }

    private void Fx(WaterSim s, float dt)
    {
        if (Running) for (int k = FxRandom.Count(70f * MazraaFx.Scale(FxKind.Spray) * dt); k > 0; k--) MazraaFx.Emit(FxKind.Spray, root.TransformPoint(inlet) + new Vector3(FxRandom.Range(-0.02f, 0.02f), 0f, FxRandom.Range(-0.02f, 0.02f)), Vector3.down * 1.6f, Drop, 0.4f, 0.3f);
        for (int i = 0; i < beds.Count && i < s.beds.Length; i++)
        {
            var v = beds[i];
            if (s.beds[i].open && s.Pumping && v.drips.Count > 0)
            {   // every dripper lets go a drop about once a second; the ring it makes in the wet soil
                for (int k = FxRandom.Count(v.drips.Count * 1.6f * MazraaFx.Scale(FxKind.Spray) * s.Rate * dt); k > 0; k--)
                {
                    Vector3 p = root.TransformPoint(v.drips[Mathf.Min(v.drips.Count - 1, (int)(FxRandom.Value * v.drips.Count))]);
                    MazraaFx.Emit(FxKind.Spray, p, Vector3.down * 0.35f, Drop, 0.22f, 0.28f); MazraaFx.Emit(FxKind.Splash, p + Vector3.down * (LineH - 0.03f), Vector3.zero, Drop, 0.35f, 0.6f);
                }
            }
            if (s.Misting) for (int k = FxRandom.Count(v.mist.Count * 3f * MazraaFx.Scale(FxKind.Mist) * dt); k > 0; k--) MazraaFx.Emit(FxKind.Mist, root.TransformPoint(v.mist[Mathf.Min(v.mist.Count - 1, (int)(FxRandom.Value * v.mist.Count))]), new Vector3(FxRandom.Range(-0.4f, 0.4f), -0.35f, FxRandom.Range(-0.4f, 0.4f)), new Color(0.92f, 0.96f, 1f, 0.16f), 0.45f, 1f);
        }
    }

    // ------------------------------------------------------------------ building

    private Material M(string part, Color c, float smooth = 0.42f, float metal = 0f) => Build.Mat(c, smooth, metal);

    private void Raise()
    {
        house = GetComponent<GreenhouseManager>(); water = house != null ? house.Water : null; root = GreenhouseHouse.Of(house);
        if (water == null || root == null) { enabled = false; return; }
        built = true; lastTank = water.Sim.tank;
        var kit = new GameObject("Water").transform; kit.SetParent(root, false);
        Material black = Build.Mat(new Color(0.07f, 0.075f, 0.08f), 0.42f), steel = Build.Mat(new Color(0.7f, 0.72f, 0.73f), 0.52f, 0.85f);
        // ---- tank, pump, filter, drum
        var tank = WaterSpot.Make(water, WaterPart.Tank, kit, "Water tank", new Vector3(WallX - 0.82f, 0.9f, UnitZ - 1.86f), new Vector3(1.46f, 1.8f, 1.46f));
        var unit = MazraaModels.Spawn("Greenhouse/WaterUnit", tank.transform); if (unit != null) unit.transform.localPosition = new Vector3(0.82f, -0.9f, 1.86f);
        var filter = WaterSpot.Make(water, WaterPart.Filter, kit, "Pump and filter", new Vector3(WallX - 0.42f, 0.5f, UnitZ - 0.15f), new Vector3(0.75f, 1f, 1.75f));
        var drum = WaterSpot.Make(water, WaterPart.Feed, kit, "Fertiliser drum", new Vector3(WallX - 0.36f, 0.42f, UnitZ + 1.12f), new Vector3(0.55f, 0.84f, 0.6f));
        // a lamp on the filter (green, yellow, red = clogged), a strip on the drum (how much is left)
        clogLamp = Build.Part(PrimitiveType.Sphere, filter.transform, new Vector3(-0.17f, 0.32f, 0.47f), new Vector3(0.05f, 0.05f, 0.05f), Lamp(2), "Clog lamp").GetComponent<MeshRenderer>();
        Build.Part(PrimitiveType.Cube, drum.transform, new Vector3(-0.208f, -0.08f, 0f), new Vector3(0.012f, 0.42f, 0.05f), black, "Level back").transform.localRotation = Quaternion.identity; feedBar = new GameObject("Level turn").transform; feedBar.SetParent(drum.transform, false); feedBar.localRotation = Quaternion.Euler(0f, 90f, 0f); feedBar.localPosition = new Vector3(-0.216f, -0.28f, 0f);
        Build.Part(PrimitiveType.Cube, feedBar, Vector3.zero, Vector3.one, Lamp(2), "Level");
        neck = new Vector3(WallX - 0.82f, 1.7f, UnitZ - 1.86f); inlet = neck + Vector3.up * 0.26f;
        float tx = WallX - 0.82f - 0.775f, tz = UnitZ - 1.86f;
        var glass = Build.Part(PrimitiveType.Cylinder, kit, new Vector3(tx, 0.83f, tz), new Vector3(0.02f, 0.7f, 0.02f), steel, "Level rod"); glass.transform.localPosition += new Vector3(0f, 0f, 0.05f);
        level = Build.Part(PrimitiveType.Cylinder, kit, new Vector3(tx, 0.5f, tz), new Vector3(0.05f, 0.3f, 0.05f), Build.Mat(new Color(0.12f, 0.5f, 0.9f), 0.9f, 0f, new Color(0.02f, 0.12f, 0.3f)), "Level").transform;
        var shine = Build.Mat(new Color(0.55f, 0.8f, 0.95f), 0.9f, 0f, new Color(0.08f, 0.2f, 0.28f)); stream = Build.Part(PrimitiveType.Cylinder, kit, inlet, new Vector3(0.034f, 0.1f, 0.034f), shine, "Stream"); stream.SetActive(false);
        foreach (float y in new[] { 0.17f, 0.83f, 1.48f }) Build.Part(PrimitiveType.Cube, kit, new Vector3(tx, y, tz + 0.03f), new Vector3(0.09f, 0.025f, 0.1f), black, "Mark");
        // ---- panel
        var spot = WaterSpot.Make(water, WaterPart.Panel, kit, "Water panel", new Vector3(WallX - 0.09f, PanelY, PanelZ), new Vector3(0.24f, 0.6f, 0.7f));
        var face = new GameObject("Face").transform; face.SetParent(spot.transform, false); face.localPosition = new Vector3(0.09f, 0f, 0f); face.localRotation = Quaternion.Euler(0f, -90f, 0f);
        MazraaModels.Spawn("Greenhouse/WaterPanel", face);
        var words = new GameObject("Screen", typeof(RectTransform)); words.transform.SetParent(face, false); words.transform.localPosition = new Vector3(0f, 0.06f, 0.175f); words.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        screen = words.AddComponent<TMPro.TextMeshPro>(); ((RectTransform)words.transform).sizeDelta = new Vector2(0.37f, 0.24f); screen.alignment = TMPro.TextAlignmentOptions.Center; screen.textWrappingMode = TMPro.TextWrappingModes.NoWrap; screen.fontSize = 0.42f; screen.enableAutoSizing = true; screen.fontSizeMax = 0.42f; screen.fontSizeMin = 0.2f;   // never off the screen screen.color = Color.white; Loc.ExcludeFromScene(screen); Loc.ApplyFont(screen);
        SignBoard.Paint(kit, new Vector3(WallX - 0.03f, PanelY + 0.45f, PanelZ + 0.1f), Quaternion.Euler(0f, 90f, 0f), 0.45f, 0.2f, 0.02f, "Water", Color.white, false);
        Build.Part(PrimitiveType.Cube, kit, new Vector3(WallX - 0.03f, PanelY + 0.45f, PanelZ + 0.1f), new Vector3(0.02f, 0.2f, 0.45f), Build.Mat(new Color(0.1f, 0.3f, 0.5f), 0.3f), "Name plate");
        // ---- beds
        var pipes = new TubeMesh(); var drips = new TubeMesh(); var mist = new TubeMesh(); float manifold = float.MaxValue; var heads = new List<Vector3>();
        for (int i = 0; i < house.Cropbeds.Count; i++)
        {
            var bed = house.Cropbeds[i]; Bounds b = Soil(bed, out var soil); var v = new BedView { soil = soil }; beds.Add(v);
            v.head = new Vector3(b.center.x, 0f, b.min.z - 0.2f); heads.Add(v.head); manifold = Mathf.Min(manifold, v.head.z - 0.02f); float top = b.max.y;
            var tap = WaterSpot.Make(water, WaterPart.Valve, kit, "Valve " + (i + 1), v.head + new Vector3(0f, 0.5f, 0f), new Vector3(0.34f, 1.1f, 0.34f), i); Vector3 o = new Vector3(0f, -0.5f, 0f);
            var riser = MazraaModels.Spawn("Greenhouse/BedValve", tap.transform); if (riser != null) riser.transform.localPosition = o;
            v.handle = new GameObject("Handle").transform; v.handle.SetParent(tap.transform, false); v.handle.localPosition = o + new Vector3(0f, 0.6f, -0.075f); MazraaModels.Spawn("Greenhouse/ValveHandle", v.handle);
            Gauge(tap.transform, o + new Vector3(0.2f, 0.55f, 0f), v);
            // two lines a hand above the soil on wire stakes, a dripper every 30 cm
            float half = Mathf.Min(0.32f, b.size.x * 0.36f), z0 = v.head.z + 0.16f, z1 = b.max.z - 0.12f, y = top + LineH; Vector3 outlet = v.head + new Vector3(0f, 0.2f, 0.16f);
            pipes.Add(0.014f, outlet, outlet + new Vector3(0f, y - 0.2f > 0f ? (y - 0.2f) * 0.5f : 0f, 0.04f), new Vector3(b.center.x, y, z0 + 0.08f)); pipes.Add(0.013f, new Vector3(b.center.x - half, y, z0 + 0.08f), new Vector3(b.center.x + half, y, z0 + 0.08f));
            var dropA = new TubeMesh(); var dropB = new TubeMesh(); int nth = 0;
            foreach (float s in new[] { -1f, 1f })
            {
                float x = b.center.x + s * half; pipes.Add(0.0105f, new Vector3(x, y, z0 + 0.08f), new Vector3(x, y, z1));
                for (float z = z0 + 0.3f; z < z1 - 0.05f; z += DripStep) { Vector3 p = new Vector3(x, y, z); drips.Add(0.017f, p + Vector3.up * 0.012f, p + Vector3.down * 0.022f); drips.Add(0.006f, p + Vector3.down * 0.02f, p + Vector3.down * 0.045f); v.drips.Add(p + Vector3.down * 0.045f); Vector3 q = p + Vector3.down * 0.05f; (nth++ % 2 == 0 ? dropA : dropB).Add(0.0085f, q, q + Vector3.down * 0.02f); }
                for (float z = z0 + 0.6f; z < z1; z += 1.5f) mist.stakes.Add(new Vector3(x, 0f, z));
            }
            v.dropsA = dropA.Emit(kit, "Drops", shine); v.dropsB = dropB.Emit(kit, "Drops", shine);
            foreach (var st in mist.stakes) pipes.Add(0.005f, new Vector3(st.x, top - 0.08f, st.z), new Vector3(st.x, y + 0.02f, st.z)); mist.stakes.Clear();
            for (float z = z0 + 1f; z < z1; z += 1.6f) { Vector3 p = new Vector3(b.center.x, 2.36f, z); v.mist.Add(p); mist.Add(0.018f, p + Vector3.up * 0.09f, p); }
            mist.Add(0.012f, new Vector3(b.center.x, 2.45f, z0), new Vector3(b.center.x, 2.45f, z1)); mist.Add(0.012f, new Vector3(b.center.x, 2.45f, z0), new Vector3(b.center.x, GreenhouseHouse.Eave, z0)); mist.Add(0.012f, new Vector3(b.center.x, 2.45f, z1), new Vector3(b.center.x, GreenhouseHouse.Eave, z1));
            // the lamp of this bed on the panel
            v.lamp = Build.Part(PrimitiveType.Sphere, face, new Vector3(0.18f - i * 0.12f, -0.16f, 0.156f), new Vector3(0.042f, 0.042f, 0.02f), Lamp(0), "Lamp " + (i + 1)).GetComponent<MeshRenderer>();
        }
        // ---- main: from the drum along the wall, across at the head of the beds, under the walk
        if (heads.Count > 0)
        {
            heads.Sort((a, c) => c.x.CompareTo(a.x)); float ox = WallX - 0.45f, oz = UnitZ + 1.6f; var run = new List<Vector3> { new Vector3(ox, 0.1f, oz), new Vector3(ox, 0.05f, oz + 0.05f), new Vector3(ox, 0.05f, manifold) };
            const float walkA = 0.5f, walkB = -0.7f;
            run.Add(new Vector3(walkA, 0.05f, manifold)); run.Add(new Vector3(walkA - 0.05f, -0.06f, manifold)); run.Add(new Vector3(walkB + 0.05f, -0.06f, manifold)); run.Add(new Vector3(walkB, 0.05f, manifold)); run.Add(new Vector3(heads[heads.Count - 1].x, 0.05f, manifold));
            pipes.Add(0.032f, run.ToArray());
            foreach (var h in heads) pipes.Add(0.024f, new Vector3(h.x, 0.05f, manifold), h + Vector3.up * 0.05f);
        }
        pipes.Emit(kit, "Pipes", black); drips.Emit(kit, "Drippers", Build.Mat(new Color(0.1f, 0.42f, 0.62f), 0.45f));
        mistRoot = new GameObject("Mist line").transform; mistRoot.SetParent(kit, false); mist.Emit(mistRoot, "Mist pipes", steel); mistRoot.gameObject.SetActive(water.Sim.hasMist);
        foreach (var b in beds) { b.dropsA?.gameObject.SetActive(false); b.dropsB?.gameObject.SetActive(false); }
        for (int i = 0; i < beds.Count; i++) { beds[i].angle = water.Sim.beds[i].open ? 0f : 90f; Show(beds[i], water.Sim.beds[i], 0f); }
    }

    // a white plate with the four bands and a pointer that climbs with the moisture: read from the door without a word
    private static void Gauge(Transform tap, Vector3 at, BedView v)
    {
        var g = new GameObject("Moisture gauge").transform; g.SetParent(tap, false); g.localPosition = at;
        Build.Part(PrimitiveType.Cube, g, new Vector3(0f, -0.25f, 0.02f), new Vector3(0.03f, 1.1f, 0.02f), Build.Mat(new Color(0.55f, 0.56f, 0.58f), 0.4f, 0.6f), "Stake");
        Build.Part(PrimitiveType.Cube, g, new Vector3(0f, 0.25f, 0f), new Vector3(0.17f, 0.56f, 0.02f), Build.Mat(new Color(0.93f, 0.93f, 0.9f), 0.3f), "Plate");
        float[] from = { 0f, 0.15f, WaterSim.Low, WaterSim.High, 1f };
        for (int k = 0; k < 4; k++) Build.Part(PrimitiveType.Cube, g, new Vector3(0.03f, (from[k] + from[k + 1]) * 0.25f, -0.008f), new Vector3(0.07f, (from[k + 1] - from[k]) * 0.5f - 0.006f, 0.012f), Build.Mat(BandColor(k), 0.3f), "Band");
        v.pointer = new GameObject("Pointer").transform; v.pointer.SetParent(g, false); v.pointer.localPosition = Vector3.zero;
        Build.Part(PrimitiveType.Cube, v.pointer, new Vector3(-0.01f, 0f, -0.018f), new Vector3(0.14f, 0.022f, 0.014f), Build.Mat(new Color(0.08f, 0.08f, 0.09f), 0.3f), "Needle");
    }

    // the bed's soil box in the house's own metres
    private Bounds Soil(Cropbed bed, out MeshRenderer[] soil)
    {
        var l = new List<MeshRenderer>(); Bounds b = new Bounds(root.InverseTransformPoint(bed.transform.position), new Vector3(0.8f, 0.2f, 8f)); bool first = true;
        foreach (var r in bed.GetComponentsInChildren<MeshRenderer>(true))
        {
            bool plant = false; for (var t = r.transform; t != null && t != bed.transform; t = t.parent) if (t.name.StartsWith("Plants") || IsFoliage(bed, t)) plant = true;
            if (plant || !r.enabled || !r.gameObject.activeInHierarchy) continue; l.Add(r); var w = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = root.InverseTransformPoint(new Vector3((i & 1) == 0 ? w.min.x : w.max.x, (i & 2) == 0 ? w.min.y : w.max.y, (i & 4) == 0 ? w.min.z : w.max.z));
                if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
            }
        }
        soil = l.ToArray(); return b;
    }
    private static bool IsFoliage(Cropbed bed, Transform t) { if (bed.foliage != null) foreach (var f in bed.foliage) if (f != null && f.transform == t) return true; return false; }

    /// <summary>Round pipes along paths, gathered into one mesh.</summary>
    private class TubeMesh
    {
        public readonly List<Vector3> stakes = new List<Vector3>();
        private readonly List<Vector3> v = new List<Vector3>(); private readonly List<int> t = new List<int>(); private const int N = 6;
        public void Add(float r, params Vector3[] path)
        {
            int start = v.Count; Vector3 side = Vector3.zero;
            for (int k = 0; k < path.Length; k++)
            {
                Vector3 d = (path[Mathf.Min(k + 1, path.Length - 1)] - path[Mathf.Max(k - 1, 0)]).normalized;
                if (side == Vector3.zero || Mathf.Abs(Vector3.Dot(side, d)) > 0.9f) side = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up);
                side = (side - d * Vector3.Dot(side, d)).normalized; Vector3 up = Vector3.Cross(d, side);
                for (int i = 0; i < N; i++) { float a = i * Mathf.PI * 2f / N; v.Add(path[k] + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * r); }
                if (k == 0) continue; int p = v.Count - 2 * N, q = v.Count - N;
                for (int i = 0; i < N; i++) { int j = (i + 1) % N; t.Add(p + i); t.Add(p + j); t.Add(q + i); t.Add(p + j); t.Add(q + j); t.Add(q + i); }
            }
            int e = v.Count - N; for (int i = 1; i + 1 < N; i++) { t.Add(start); t.Add(start + i + 1); t.Add(start + i); t.Add(e); t.Add(e + i); t.Add(e + i + 1); }
        }
        public Transform Emit(Transform parent, string name, Material m)
        {
            if (v.Count == 0) return null; var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = ProcMesh.Finish(name, v, t); var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return go.transform;
        }
    }
}
