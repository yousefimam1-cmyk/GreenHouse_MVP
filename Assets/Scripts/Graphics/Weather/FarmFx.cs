using System.Collections.Generic;
using UnityEngine;

/// <summary>What was hit, for MazraaFx bursts (building, crafting, gathering, harvest).</summary>
public enum FxHit { Soil, Sand, Wood, Stone, Metal, Plant, Water, Straw }

/// <summary>
/// Effects of work and life on the farm: dust behind wheels and hooves, soil thrown by the implement, irrigation spray that
/// follows the pivot arm, smoke, fires and lanterns (FxSource), and the small juice of harvest, building and crafting.
/// Other systems: FarmFx.Hit(FxHit.Wood, position), FarmFx.Done(position) when something is finished, FarmFx.AddWalker(transform)
/// for animals that are not an Actor. Everything is skipped far from the camera and drawn from MazraaFx's pool.
/// </summary>
[MazraaSystem(75)]
public class FarmFx : MonoBehaviour
{
    public static FarmFx Instance { get; private set; }
    public const float WheelRange = 90f, HoofRange = 45f, SprayRange = 110f, SourceRange = 80f;
    public static readonly Color Soil = new Color(0.4f, 0.29f, 0.19f, 0.42f), SandDust = new Color(0.82f, 0.68f, 0.48f, 0.38f), RoadDust = new Color(0.72f, 0.62f, 0.48f, 0.3f), Water = new Color(0.86f, 0.93f, 1f, 0.3f);

    private static readonly List<Transform> extra = new List<Transform>();
    private Vehicle[] vehicles = new Vehicle[0];
    private VehicleVisuals[] visuals = new VehicleVisuals[0];
    private struct Walker { public Transform t; public Vector3 last; public float step; }
    private readonly List<Walker> walkers = new List<Walker>();
    private float scan;
    public int Walkers => walkers.Count;
    public int SprayingNow { get; private set; }
    public int LitSources { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; extra.Clear(); }

    private void Awake() => Instance = this;
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void OnEnable()
    {
        GameEvents.Harvested += OnBed; GameEvents.Custom += OnCustom;
        FieldEvents.Worked += OnWorked; FieldEvents.Harvested += OnField;
    }

    private void OnDisable()
    {
        GameEvents.Harvested -= OnBed; GameEvents.Custom -= OnCustom;
        FieldEvents.Worked -= OnWorked; FieldEvents.Harvested -= OnField;
    }

    // ------------------------------------------------------------------ for other systems
    /// <summary>An animal (or person) that kicks up dust when it walks and is not an Actor.</summary>
    public static void AddWalker(Transform t) { if (t != null && !extra.Contains(t)) extra.Add(t); }

    /// <summary>Something was struck: chips and a puff in the colour of the material.</summary>
    public static void Hit(FxHit what, Vector3 at)
    {
        switch (what)
        {
            case FxHit.Wood: MazraaFx.Burst(FxKind.Chip, at, 9, new Color(0.62f, 0.45f, 0.27f, 1f), 2.2f, 0.08f, 0.9f); Puff(at, new Color(0.7f, 0.58f, 0.42f, 0.25f), 2, 0.6f); break;
            case FxHit.Stone: MazraaFx.Burst(FxKind.Chip, at, 8, new Color(0.62f, 0.58f, 0.52f, 1f), 2.6f, 0.08f, 0.8f); Puff(at, new Color(0.75f, 0.7f, 0.62f, 0.35f), 3, 0.8f); break;
            case FxHit.Metal: MazraaFx.Burst(FxKind.Spark, at, 10, new Color(1f, 0.72f, 0.35f, 1f), 2.8f, 0.04f); break;
            case FxHit.Plant: MazraaFx.Burst(FxKind.Leaf, at, 7, new Color(0.36f, 0.52f, 0.18f, 1f), 1.6f, 0.25f); break;
            case FxHit.Straw: MazraaFx.Burst(FxKind.Leaf, at, 8, new Color(0.84f, 0.7f, 0.38f, 1f), 1.8f, 0.3f, 0.8f); Puff(at, new Color(0.85f, 0.76f, 0.55f, 0.25f), 2, 0.8f); break;
            case FxHit.Water: MazraaFx.Burst(FxKind.Spray, at, 14, new Color(Water.r, Water.g, Water.b, 0.55f), 2f, 0.15f, 0.7f); break;
            case FxHit.Sand: MazraaFx.Burst(FxKind.Chip, at, 6, new Color(0.8f, 0.65f, 0.45f, 1f), 1.6f, 0.12f, 0.6f); Puff(at, SandDust, 3, 0.8f); break;
            default: MazraaFx.Burst(FxKind.Chip, at, 7, new Color(0.36f, 0.26f, 0.17f, 1f), 1.8f, 0.12f, 0.8f); Puff(at, Soil, 2, 0.7f); break;
        }
    }

    /// <summary>Something is finished (built, crafted, delivered): a soft ring of dust and a few warm glints. No flash.</summary>
    public static void Done(Vector3 at, float radius = 0.8f)
    {
        for (int i = 0; i < 10; i++)
        {
            float a = i * 0.62832f; var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            MazraaFx.Emit(FxKind.Dust, at + d * radius + Vector3.up * 0.1f, d * 1.1f + Vector3.up * 0.25f, SandDust, 0.9f);
        }
        MazraaFx.Burst(FxKind.Glow, at + Vector3.up * 0.6f, 5, new Color(1f, 0.82f, 0.45f, 0.4f), 0.7f, radius, 0.12f);
    }

    private static void Puff(Vector3 at, Color c, int n, float size)
    {
        for (int i = 0; i < n; i++) MazraaFx.Emit(FxKind.Dust, at, new Vector3(FxRandom.Range(-0.5f, 0.5f), FxRandom.Range(0.2f, 0.7f), FxRandom.Range(-0.5f, 0.5f)), c, size);
    }

    // ------------------------------------------------------------------ events
    private static Vector3 Front()
    {
        var cam = FoliageGrass.ViewCamera();
        if (cam == null) return Vector3.zero;
        Vector3 f = cam.transform.forward; f.y = 0f;
        return cam.transform.position + (f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward) * 1.8f - Vector3.up * 0.5f;
    }

    private void OnBed(Cropbed bed, float kg)
    {
        if (bed == null) return;
        Vector3 p = bed.transform.position + Vector3.up * 0.7f;
        MazraaFx.Burst(FxKind.Leaf, p, 12, new Color(0.38f, 0.55f, 0.2f, 1f), 2f, 0.9f);
        MazraaFx.Burst(FxKind.Glow, p + Vector3.up * 0.4f, 4, new Color(1f, 0.85f, 0.5f, 0.35f), 0.6f, 0.9f, 0.12f);
    }

    private float straw;
    private void OnField(FarmField f, string crop, float kg)
    {
        if (Time.time < straw) return;
        straw = Time.time + 0.4f;
        var v = Vehicle.Current; Vector3 at = v != null ? v.transform.position + v.transform.forward * 1.5f + Vector3.up : Front();
        Hit(crop == "wheat" || crop == "barley" || crop == "rice" || crop == "corn" ? FxHit.Straw : FxHit.Plant, at);
    }

    private void OnWorked(FarmField f, FieldTool tool, int cells)
    {
        var v = Vehicle.Current;
        bool soil = tool == FieldTool.Cultivator || tool == FieldTool.Plough || tool == FieldTool.Seeder || tool == FieldTool.Roller;
        if (v != null && (soil || tool == FieldTool.Mulcher || tool == FieldTool.Mower || tool == FieldTool.Harvester))
        {   // low clods behind the implement: the furrow stays visible
            Vector3 back = v.transform.position - v.transform.forward * 2.6f, side = v.transform.right;
            int n = Mathf.Min(4, 1 + cells);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = back + side * FxRandom.Range(-1.1f, 1.1f); p.y = Build.GroundY(p) + 0.1f;
                if (soil) MazraaFx.Emit(FxKind.Chip, p, -v.transform.forward * 0.8f + new Vector3(FxRandom.Range(-0.7f, 0.7f), FxRandom.Range(0.9f, 1.9f), FxRandom.Range(-0.7f, 0.7f)), new Color(0.33f, 0.23f, 0.15f, 1f), 1.4f);
                else MazraaFx.Emit(FxKind.Leaf, p + Vector3.up * 0.4f, new Vector3(FxRandom.Range(-1f, 1f), 1.3f, FxRandom.Range(-1f, 1f)), new Color(0.6f, 0.58f, 0.28f, 1f));
            }
            if (soil && FxRandom.Value < 0.5f) MazraaFx.Kick(back + side * FxRandom.Range(-1f, 1f), Vector3.zero, 0.25f, Soil, 0.8f);
        }
        else if (tool == FieldTool.Hoe) Hit(FxHit.Soil, Front());
        else if (tool == FieldTool.WateringCan) Hit(FxHit.Water, Front());
        else if (tool == FieldTool.HandSow) Puff(Front(), Soil, 1, 0.5f);
    }

    private void OnCustom(string type, float amount)
    {
        if (string.IsNullOrEmpty(type)) return;
        if (type == "craft") Done(Front(), 0.4f);   // building pieces call Hit / Done themselves, with the right place
    }

    // ------------------------------------------------------------------ frame
    private void Update()
    {
        if (!MazraaFx.Ready) return;
        float dt = Time.deltaTime; if (dt <= 0f) return;
        var cam = FoliageGrass.ViewCamera(); if (cam == null) return;
        Vector3 eye = cam.transform.position;
        scan -= Time.unscaledDeltaTime;
        if (scan <= 0f) { scan = 5f; Rescan(); }
        Wheels(eye, dt);
        Hooves(eye, dt);
        Spray(eye, dt);
        Sources(eye, dt);
    }

    /// <summary>New vehicles and animals (every 5 seconds; the only allocation of the system).</summary>
    private void Rescan()
    {
        vehicles = FindObjectsByType<Vehicle>(FindObjectsSortMode.None);
        if (visuals.Length != vehicles.Length) visuals = new VehicleVisuals[vehicles.Length];
        for (int i = 0; i < vehicles.Length; i++) visuals[i] = vehicles[i] != null ? vehicles[i].GetComponent<VehicleVisuals>() : null;
        for (int i = walkers.Count - 1; i >= 0; i--) if (walkers[i].t == null) walkers.RemoveAt(i);
        foreach (var a in FindObjectsByType<Actor>(FindObjectsSortMode.None)) if (a != null && a.mode != ActorMode.Fly && a.mode != ActorMode.Driver && a.mode != ActorMode.Stand) Track(a.transform);
        for (int i = extra.Count - 1; i >= 0; i--) { if (extra[i] == null) extra.RemoveAt(i); else Track(extra[i]); }
    }

    private void Track(Transform t)
    {
        for (int i = 0; i < walkers.Count; i++) if (walkers[i].t == t) return;
        walkers.Add(new Walker { t = t, last = t.position });
    }

    private static bool Near(Vector3 a, Vector3 b, float r) { float x = a.x - b.x, z = a.z - b.z; return x * x + z * z < r * r; }

    private void Wheels(Vector3 eye, float dt)
    {
        for (int i = 0; i < vehicles.Length; i++)
        {
            var v = vehicles[i]; if (v == null || visuals[i] == null) continue;
            float speed = Mathf.Abs(v.Speed);
            if (speed < 1f || !Near(v.transform.position, eye, WheelRange)) continue;
            if (v.SurfaceWet || (WeatherFX.Instance != null && WeatherFX.Instance.Model.Puddles > 0.35f))
            {   // wet road: spray instead of dust
                if (v.SurfaceNow != DriveSurface.Asphalt || speed < 4f) continue;
                int w = FxRandom.Count(speed * 2.2f * MazraaFx.Scale(FxKind.Spray) * dt);
                for (int k = 0; k < w; k++) MazraaFx.Emit(FxKind.Spray, Wheel(v), -v.transform.forward * speed * 0.25f + new Vector3(FxRandom.Range(-0.6f, 0.6f), 1.4f, FxRandom.Range(-0.6f, 0.6f)), Water, 1.2f, 0.7f);
                continue;
            }
            float rate = visuals[i].DustRate; if (rate <= 0.1f) continue;
            float strength = Mathf.Clamp01(speed / 14f);
            Color c = v.SurfaceNow == DriveSurface.Sand ? SandDust : v.SurfaceNow == DriveSurface.Field ? new Color(Soil.r * 1.3f, Soil.g * 1.3f, Soil.b * 1.3f, 0.3f) : RoadDust;
            int n = FxRandom.Count(rate * MazraaFx.Scale(FxKind.Dust) * dt);
            for (int k = 0; k < n; k++) MazraaFx.Kick(Wheel(v), v.transform.forward * Mathf.Sign(v.Speed), strength, c, 1f + strength);
        }
    }

    /// <summary>Ground under one of the back wheels (a random wheel when the model names none).</summary>
    private static Vector3 Wheel(Vehicle v)
    {
        var w = v.wheels;
        if (w != null && w.Length > 0)
        {
            Transform best = null; bool rear = v.Speed >= 0f;
            for (int k = 0; k < 3; k++)
            {
                var t = w[Mathf.Min(w.Length - 1, (int)(FxRandom.Value * w.Length))]; if (t == null) continue;
                if (best == null || v.transform.InverseTransformPoint(t.position).z < v.transform.InverseTransformPoint(best.position).z == rear) best = t;
            }
            if (best != null) return new Vector3(best.position.x, v.transform.position.y - 0.05f, best.position.z);
        }
        return v.transform.position - v.transform.forward * 1.5f + v.transform.right * (FxRandom.Value < 0.5f ? -0.8f : 0.8f);
    }

    private void Hooves(Vector3 eye, float dt)
    {
        bool wet = WeatherFX.Instance != null && WeatherFX.Instance.Model.Puddles > 0.2f;
        for (int i = 0; i < walkers.Count; i++)
        {
            var w = walkers[i]; if (w.t == null) continue;
            Vector3 p = w.t.position, d = p - w.last; d.y = 0f; w.last = p;
            float m = d.magnitude;
            if (m > 3f || m < 1e-4f) { walkers[i] = w; continue; }   // teleported, or standing
            w.step += m;
            if (w.step > 0.55f)
            {
                w.step = 0f;
                float speed = m / dt;
                if (!wet && speed > 0.5f && Near(p, eye, HoofRange)) MazraaFx.Kick(p, d / m, Mathf.Clamp01(speed / 7f) * 0.7f, SandDust, 0.6f);
            }
            walkers[i] = w;
        }
    }

    // ------------------------------------------------------------------ irrigation
    private void Spray(Vector3 eye, float dt)
    {
        SprayingNow = 0;
        var sys = IrrigationSystem.Instance; if (sys == null || sys.Net == null) return;
        var nodes = sys.Net.Nodes; float scale = MazraaFx.Scale(FxKind.Spray);
        for (int i = 0; i < nodes.Count; i++)
        {
            var n = nodes[i];
            if (!n.IsEmitter || !n.running || n.delivered <= 0f || n.kind == IrrKind.Drip || !Near(n.pos, eye, SprayRange + n.size)) continue;
            SprayingNow++;
            if (n.kind == IrrKind.Pivot)
            {   // a curtain of fine drops under the arm
                Vector3 dir = Quaternion.Euler(0f, n.angle, 0f) * Vector3.forward, side = new Vector3(dir.z, 0f, -dir.x); float y = Build.GroundY(n.pos) + 2.9f;
                int c = FxRandom.Count(170f * scale * dt);
                for (int k = 0; k < c; k++) { Vector3 p = n.pos + dir * (FxRandom.Value * n.size); p.y = y; MazraaFx.Emit(FxKind.Spray, p, side * FxRandom.Range(-1.5f, 1.5f) + Vector3.down * 0.5f, Water, 1.2f, 0.75f); }
            }
            else if (n.kind == IrrKind.Linear)
            {
                var ff = FarmFields.Instance; var f = ff != null ? ff.Find(n.field) : null; if (f == null) continue;
                float t = n.angle <= 1f ? n.angle : 2f - n.angle, y = Build.GroundY(f.center) + 2.7f; int c = FxRandom.Count(150f * scale * dt);
                for (int k = 0; k < c; k++) { Vector3 p = f.center + f.Rotation * new Vector3((t - 0.5f) * f.width, 0f, (FxRandom.Value - 0.5f) * f.depth); p.y = y; MazraaFx.Emit(FxKind.Spray, p, new Vector3(FxRandom.Range(-1.2f, 1.2f), -0.5f, FxRandom.Range(-1.2f, 1.2f)), Water, 1.2f, 0.7f); }
            }
            else if (n.kind == IrrKind.Sprinkler)
            {   // one jet that turns
                float a = Time.time * 1.1f + n.id, reach = Mathf.Sqrt(Mathf.Max(1f, n.size) * 9.81f * 0.75f); Vector3 at = n.pos; at.y = Build.GroundY(n.pos) + 1.25f;
                int c = FxRandom.Count(60f * scale * dt);
                for (int k = 0; k < c; k++) { float b = a + FxRandom.Range(-0.08f, 0.08f), s = reach * (0.6f + 0.4f * FxRandom.Value); MazraaFx.Emit(FxKind.Spray, at, new Vector3(Mathf.Cos(b) * s * 0.75f, s * 0.6f, Mathf.Sin(b) * s * 0.75f), Water, 0.8f, 1.15f); }
            }
            else
            {   // flood gate: white water at the outlet
                int c = FxRandom.Count(26f * scale * dt); Vector3 at = n.pos; at.y = Build.GroundY(n.pos) + 0.2f;
                for (int k = 0; k < c; k++) MazraaFx.Emit(FxKind.Spray, at + new Vector3(FxRandom.Range(-0.4f, 0.4f), 0f, FxRandom.Range(-0.2f, 0.2f)), new Vector3(FxRandom.Range(-0.4f, 0.4f), 0.9f, FxRandom.Range(-0.4f, 0.4f)), Water, 0.9f, 0.5f);
            }
        }
    }

    // ------------------------------------------------------------------ fire, smoke, lanterns
    private void Sources(Vector3 eye, float dt)
    {
        LitSources = 0;
        var clock = WorldClock.Instance;
        float hour = clock != null ? (6f + clock.DayProgress * 24f) % 24f : 12f, sun = clock != null ? clock.SunHeight : 1f;
        bool dark = sun < 0.12f, calm = MazraaFx.Calm; float slow = calm ? 0.6f : 1f;
        Vector3 wind = new Vector3(-0.6f, 0f, -0.8f) * (0.15f + 1.6f * DesertWeatherFX.Wind01);
        for (int i = 0; i < FxSource.All.Count; i++)
        {
            var s = FxSource.All[i]; if (s == null) continue;
            Vector3 p = s.transform.position;
            float range = s.kind == FxSourceKind.Chimney ? SourceRange * 4f : SourceRange;
            bool near = Near(p, eye, range), lit = near && s.Lit(hour);
            s.Burn(lit, eye);
            s.Glow(lit && dark && Near(p, eye, 45f), calm);
            if (!lit) continue;
            LitSources++;
            p = s.Point; float z = s.size;
            switch (s.kind)
            {
                case FxSourceKind.CampFire:
                case FxSourceKind.Torch:
                {
                    float k = s.kind == FxSourceKind.Torch ? 0.45f : 1f; z *= k;
                    for (int n = FxRandom.Count(7f * k * dt); n > 0; n--) MazraaFx.Emit(FxKind.Fire, p + Disk(0.2f * z) + Vector3.up * 0.45f * z, wind * 0.3f + Vector3.up * FxRandom.Range(0.5f, 1.1f) * slow, Color.Lerp(new Color(1f, 0.33f, 0.07f, 0.75f), new Color(1f, 0.62f, 0.2f, 0.75f), FxRandom.Value), z);
                    for (int n = FxRandom.Count(5f * k * dt); n > 0; n--) MazraaFx.Emit(FxKind.Ember, p + Disk(0.2f * z), wind * 0.6f + Vector3.up * FxRandom.Range(0.7f, 1.4f), new Color(1f, 0.5f, 0.15f, 1f));
                    for (int n = FxRandom.Count(3.5f * k * dt); n > 0; n--) MazraaFx.Emit(FxKind.Smoke, p + Vector3.up * 0.95f * z, wind + Vector3.up * 0.9f, new Color(0.36f, 0.34f, 0.33f, 0.2f), z);
                    break;
                }
                case FxSourceKind.OvenSmoke:
                    for (int n = FxRandom.Count(6f * dt); n > 0; n--) MazraaFx.Emit(FxKind.Smoke, p + Disk(0.1f), wind + Vector3.up * 0.8f, new Color(0.72f, 0.7f, 0.68f, 0.24f), z);
                    break;
                case FxSourceKind.Chimney:
                    for (int n = FxRandom.Count(3f * dt); n > 0; n--) MazraaFx.Emit(FxKind.Smoke, p, wind * 1.6f + Vector3.up * 1.6f, new Color(0.5f, 0.48f, 0.47f, 0.28f), z * 3f, 2f);
                    break;
                case FxSourceKind.Lantern:
                    if (!dark) break;
                    if (Near(p, eye, 40f)) for (int n = FxRandom.Count(1.2f * dt); n > 0; n--) MazraaFx.Emit(FxKind.Glow, p, Vector3.zero, new Color(1f, 0.66f, 0.3f, 0.16f), z, 2.5f);
                    if (Near(p, eye, 18f)) for (int n = FxRandom.Count(0.8f * dt); n > 0; n--) MazraaFx.Emit(FxKind.Mote, p + new Vector3(FxRandom.Range(-0.4f, 0.4f), FxRandom.Range(-0.2f, 0.4f), FxRandom.Range(-0.4f, 0.4f)), Vector3.zero, new Color(1f, 0.9f, 0.7f, 0.9f), 1.3f, 0.6f);
                    break;
            }
        }
    }

    private static Vector3 Disk(float r) { float a = FxRandom.Value * 6.2832f; r *= Mathf.Sqrt(FxRandom.Value); return new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r); }

    // ------------------------------------------------------------------ props
    /// <summary>Ring of stones with a fire (camps, yards). Lit from dusk to midnight unless always is set.</summary>
    public static GameObject BuildCampFire(Transform parent, Vector3 pos, bool always = false)
    {
        var go = new GameObject("Camp fire");
        go.transform.SetParent(parent, true); go.transform.position = pos;
        var stone = Build.Mat(new Color(0.42f, 0.38f, 0.33f), 0.08f); var log = Build.Mat(new Color(0.2f, 0.13f, 0.08f), 0.05f); var ash = Build.Mat(new Color(0.16f, 0.14f, 0.13f), 0.02f);
        Build.Part(PrimitiveType.Cylinder, go.transform, new Vector3(0f, 0.02f, 0f), new Vector3(0.9f, 0.02f, 0.9f), ash, "Ash");
        for (int i = 0; i < 9; i++)
        {
            float a = i * 0.698f, s = 0.16f + 0.08f * FxRandom.Hash(i, 3, 9);
            Build.Part(PrimitiveType.Sphere, go.transform, new Vector3(Mathf.Cos(a) * 0.48f, s * 0.35f, Mathf.Sin(a) * 0.48f), new Vector3(s * 1.4f, s, s * 1.1f), stone, "Stone", new Vector3(0f, i * 47f, 0f));
        }
        for (int i = 0; i < 4; i++) Build.Part(PrimitiveType.Cylinder, go.transform, new Vector3(0f, 0.14f, 0f), new Vector3(0.08f, 0.32f, 0.08f), log, "Log", new Vector3(68f, i * 45f + 10f, 0f));
        foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        var src = FxSource.Add(go.transform, FxSourceKind.CampFire, new Vector3(0f, 0.16f, 0f));
        if (!always) { src.fromHour = 17f; src.toHour = 0.5f; }
        return go;
    }

    /// <summary>Clay bread oven (tannour in Najd, forn baladi in the Delta): smokes at breakfast and before sunset.</summary>
    public static GameObject BuildOven(Transform parent, Vector3 pos, Quaternion rot)
    {
        var go = new GameObject("Clay oven");
        go.transform.SetParent(parent, true); go.transform.SetPositionAndRotation(pos, rot);
        var clay = LookLibrary.Get(LookMat.MudBrick) ?? Build.Mat(new Color(0.62f, 0.45f, 0.3f), 0.05f); var dark = Build.Mat(new Color(0.07f, 0.05f, 0.04f), 0f);
        Build.Part(PrimitiveType.Cube, go.transform, new Vector3(0f, 0.25f, 0f), new Vector3(1.5f, 0.5f, 1.3f), clay, "Bench");
        Build.Part(PrimitiveType.Sphere, go.transform, new Vector3(0f, 0.55f, 0f), new Vector3(1.25f, 1.1f, 1.15f), clay, "Dome");
        Build.Part(PrimitiveType.Sphere, go.transform, new Vector3(0f, 0.68f, 0.47f), new Vector3(0.44f, 0.38f, 0.28f), dark, "Mouth");
        Build.Part(PrimitiveType.Cylinder, go.transform, new Vector3(0f, 1.12f, -0.2f), new Vector3(0.2f, 0.16f, 0.2f), clay, "Vent");
        foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        var box = go.AddComponent<BoxCollider>(); box.center = new Vector3(0f, 0.5f, 0f); box.size = new Vector3(1.5f, 1f, 1.3f);
        go.layer = DesertProps.PropLayer;
        var a = FxSource.Add(go.transform, FxSourceKind.OvenSmoke, new Vector3(0f, 1.3f, -0.2f)); a.fromHour = 6f; a.toHour = 8.5f;
        var b = FxSource.Add(go.transform, FxSourceKind.OvenSmoke, new Vector3(0f, 1.3f, -0.2f)); b.fromHour = 15.5f; b.toHour = 18.5f;
        return go;
    }
}
