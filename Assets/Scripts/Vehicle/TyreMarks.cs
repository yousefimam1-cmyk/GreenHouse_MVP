using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The marks wheels leave on sand, soil and gravel (none on asphalt), behind the vehicle you drive and every machine near you.
/// Dry ground takes a shallow smear, damp ground a lugged print, wet ground a rut with soil pushed up at both sides; in worked
/// soil the ridges under the wheel are pressed flat as well (FieldRidges). A mark stays a day, pales on the next morning and is
/// gone the morning after; about 1,600 m stay. Ten meshes in a ring: only the one being written is sent to the card.
/// </summary>
[MazraaSystem(77)]
public class TyreMarks : MonoBehaviour
{
    public const int Meshes = 10, PerMesh = 240, Max = Meshes * PerMesh, Row = 5, PerPiece = Row * 4;
    public const float Step = 0.65f, HalfWidth = 0.3f, Range = 70f;
    public int Pieces { get; private set; }
    public static TyreMarks Instance { get; private set; }

    private class Trail { public Vector3 at, side; public bool drawing; public float run; }
    private readonly Dictionary<Vehicle, Trail> trails = new Dictionary<Vehicle, Trail>();
    private readonly Mesh[] mesh = new Mesh[Meshes]; private readonly Vector3[][] v = new Vector3[Meshes][], n = new Vector3[Meshes][]; private readonly Vector2[][] uv = new Vector2[Meshes][];
    private readonly byte[] age = new byte[Max];   // 0 empty, 1 fresh, 2 yesterday's
    private readonly bool[] changed = new bool[Meshes];
    private Vehicle[] near = new Vehicle[0]; private float scan; private int head; private GameObject go; private static Texture2D print;

    private void OnEnable() { Instance = this; GameEvents.RegionChanged += OnRegion; GameEvents.NewGameStarted += Clear; WorldClock.DayStarted += OnDay; }
    private void OnDisable() { GameEvents.RegionChanged -= OnRegion; GameEvents.NewGameStarted -= Clear; WorldClock.DayStarted -= OnDay; }
    private void OnRegion(string id) { if (go != null) Destroy(go); go = null; Clear(); }

    public void Clear()
    {
        for (int m = 0; m < Meshes; m++) { if (v[m] == null) continue; System.Array.Clear(v[m], 0, v[m].Length); if (go != null && mesh[m] != null) mesh[m].vertices = v[m]; }
        System.Array.Clear(age, 0, Max); head = 0; Pieces = 0; trails.Clear();
    }

    /// <summary>Ground that takes a mark.</summary>
    public static bool Soft(DriveSurface s) => s == DriveSurface.Sand || s == DriveSurface.Field || s == DriveSurface.WetField || s == DriveSurface.DirtRoad;

    /// <summary>How deep a wheel goes, 0..3: a smear on dry hard ground, a print in dry soil, lugs in damp soil, a rut in mud.</summary>
    public static int Depth(DriveSurface s, float moisture) => s == DriveSurface.WetField || moisture > 0.85f ? 3 : moisture > 0.6f ? 2 : s == DriveSurface.DirtRoad ? 0 : 1;

    /// <summary>A new morning: yesterday's marks are pale, the ones before are gone.</summary>
    public void OnDay(int day = 0)
    {
        for (int i = 0; i < Max; i++)
        {
            if (age[i] == 0) continue; int m = i / PerMesh, o = i % PerMesh * PerPiece; if (v[m] == null) continue; changed[m] = true;
            if (age[i] == 1) { age[i] = 2; for (int k = 0; k < PerPiece; k++) uv[m][o + k].x = uv[m][o + k].x % 0.25f; }
            else { age[i] = 0; Pieces--; for (int k = 0; k < PerPiece; k++) v[m][o + k] = Vector3.zero; }
        }
        Send();
    }

    private void LateUpdate()
    {
        scan -= Time.unscaledDeltaTime;
        if (scan <= 0f) { scan = 3f; near = FindObjectsByType<Vehicle>(FindObjectsSortMode.None); }
        var cam = FoliageGrass.ViewCamera(); Vector3 eye = cam != null ? cam.transform.position : Vehicle.Current != null ? Vehicle.Current.transform.position : Vector3.zero;
        foreach (var car in near)
        {
            if (car == null) continue; bool mine = car == Vehicle.Current;
            if (!mine && (Mathf.Abs(car.Speed) < 0.2f || (car.transform.position - eye).sqrMagnitude > Range * Range)) { if (trails.TryGetValue(car, out var idle)) idle.drawing = false; continue; }
            Track(car);
        }
        Send();
    }

    private void Track(Vehicle car)
    {
        Transform t = car.transform; Vector3 p = t.position - t.forward * (car.BodyHalfExtents.z * 0.5f);
        if (!trails.TryGetValue(car, out var tr)) { trails[car] = new Trail { at = p }; return; }
        Vector3 d = p - tr.at; d.y = 0f; float len = d.magnitude;
        if (!tr.drawing && len > 6f) { tr.at = p; return; }
        if (len < Step) return;
        var ground = DriveSurfaces.At(p); if (len > 6f || !Soft(ground)) { tr.at = p; tr.drawing = false; return; }   // moved by a jump, or on a hard road
        float gauge = Mathf.Max(0.4f, car.BodyHalfExtents.x * 0.8f); Vector3 f = d * (1f / len), side = new Vector3(f.z, 0f, -f.x) * gauge;
        if (!tr.drawing) { tr.side = side; tr.drawing = true; }
        if (go == null && !Build()) return;
        var field = FarmFields.Instance != null ? FarmFields.Instance.FieldAt(p) : null; int cell = field != null ? field.CellAt(p) : -1;
        float wet = cell >= 0 ? field.Get(FieldLayer.Moisture, cell) : car.SurfaceWet ? 0.9f : WeatherFX.Instance != null ? WeatherFX.Instance.Model.Puddles : 0f;
        int depth = Depth(ground, wet), m = head / PerMesh, o = head % PerMesh * PerPiece; float wide = HalfWidth * Mathf.Clamp(car.BodyHalfExtents.x / 1.1f, 0.6f, 1.3f), berm = depth == 3 ? 0.055f : depth == 2 ? 0.03f : 0.012f;
        float lift = field != null ? 0f : ground == DriveSurface.DirtRoad ? 0.055f : 0.02f, r0 = tr.run, r1 = tr.run + len / 1.2f;
        for (int k = 0; k < 2; k++)
        {
            float s = k == 0 ? -1f : 1f; Vector3 a = tr.at + tr.side * s, b = p + side * s;
            if (field != null) { a.y = b.y = field.center.y + FieldRidges.Lift + 0.022f; if (field.View != null) { field.View.Press(b, wide * 0.6f, depth >= 2); field.View.Press((a + b) * 0.5f, wide * 0.6f, depth >= 2); } }
            else { a.y = global::Build.GroundY(a) + lift; b.y = global::Build.GroundY(b) + lift; }
            for (int e = 0; e < 2; e++)
            {
                Vector3 c = e == 0 ? a : b, u = (e == 0 ? tr.side : side).normalized; int q = o + k * Row * 2 + e * Row; float run = e == 0 ? r0 : r1;
                for (int x = 0; x < Row; x++)
                {   // foot, crest of the pushed-up soil, bed, crest, foot; the normals carry the shape further than the height does
                    float across = x == 0 ? -1f : x == 1 ? -0.62f : x == 2 ? 0f : x == 3 ? 0.62f : 1f; bool crest = x == 1 || x == 3; float tilt = (x == 0 ? -0.35f : x == 1 ? 0.55f : x == 3 ? -0.55f : x == 4 ? 0.35f : 0f) * (0.5f + depth * 0.35f);
                    v[m][q + x] = c + u * (across * wide) + Vector3.up * (crest ? berm : 0f); n[m][q + x] = (Vector3.up + u * tilt).normalized; uv[m][q + x] = new Vector2((depth + 0.5f + across * 0.47f) * 0.25f, run);
                }
            }
        }
        if (age[head] == 0) Pieces++; age[head] = 1; changed[m] = true; head = (head + 1) % Max; tr.run = r1 > 64f ? r1 - 64f : r1; tr.at = p; tr.side = side;
    }

    /// <summary>A tool worked this strip: the marks on it are gone, and only there.</summary>
    public void Wipe(Vector3 a, Vector3 b, float width)
    {
        if (go == null) return; a.y = b.y = 0f; float r = width * 0.5f + 0.1f;
        for (int i = 0; i < Max; i++)
        {
            if (age[i] == 0) continue; int m = i / PerMesh, o = i % PerMesh * PerPiece;
            for (int k = 0; k < 2; k++)
            {
                int q = o + k * Row * 2; Vector3 p = v[m][q + 2]; p.y = 0f; if (p.x == 0f && p.z == 0f || Mathf.Abs(p.x - b.x) > r + 9f || Mathf.Abs(p.z - b.z) > r + 9f || WorldShape.Seg(p, a, b, out _) > r) continue;
                System.Array.Clear(v[m], q, Row * 2); changed[m] = true;
            }
        }
    }

    private void Send()
    {
        if (go == null) return;
        for (int m = 0; m < Meshes; m++) { if (!changed[m]) continue; changed[m] = false; mesh[m].vertices = v[m]; mesh[m].normals = n[m]; mesh[m].uv = uv[m]; }
    }

    private bool Build()
    {
        var basis = GroundEdge.Mat(Regions.CurrentId == "nile_delta" ? new Color(0.3f, 0.235f, 0.17f, 0.9f) : new Color(0.56f, 0.435f, 0.305f, 0.85f)); if (basis == null) return false;
        var mat = new Material(basis) { name = "Tyre marks" }; Rp.SetBaseMap(mat, Print()); mat.mainTexture = Print();
        go = new GameObject("Tyre marks"); go.transform.SetParent(transform, false); go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var t = new int[PerMesh * 2 * (Row - 1) * 6];
        for (int i = 0, o = 0; i < PerMesh * 2; i++) for (int x = 0; x < Row - 1; x++)
        { int a = i * Row * 2 + x, b = a + Row; t[o++] = a; t[o++] = b; t[o++] = b + 1; t[o++] = a; t[o++] = b + 1; t[o++] = a + 1; }
        for (int m = 0; m < Meshes; m++)
        {
            v[m] = new Vector3[PerMesh * PerPiece]; n[m] = new Vector3[PerMesh * PerPiece]; uv[m] = new Vector2[PerMesh * PerPiece];
            for (int i = 0; i < n[m].Length; i++) n[m][i] = Vector3.up;
            mesh[m] = new Mesh { name = "Tyre marks " + m }; mesh[m].vertices = v[m]; mesh[m].uv = uv[m]; mesh[m].normals = n[m]; mesh[m].triangles = t; mesh[m].bounds = new Bounds(Vector3.zero, Vector3.one * 12000f);
            var g = new GameObject("Marks"); g.transform.SetParent(go.transform, false); g.AddComponent<MeshFilter>().sharedMesh = mesh[m]; var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = true;
        }
        return true;
    }

    /// <summary>Four prints side by side (smear, dry print, lugs, mud): dark bed, slanted lugs left and right, ragged sides.</summary>
    public static Texture2D Print()
    {
        if (print != null) return print;
        const int col = 64, h = 256; var px = new Color32[col * 4 * h];
        for (int d = 0; d < 4; d++) for (int y = 0; y < h; y++) for (int x = 0; x < col; x++)
        {
            float a = (x + 0.5f) / col * 2f - 1f, u = Mathf.Abs(a), noise = FxRandom.Hash(x / 3 + d * 97, y / 3, 5), fine = FxRandom.Hash(x + d * 97, y, 9);
            float edge = 0.72f + (noise - 0.5f) * 0.16f, bed = Mathf.Clamp01((edge - u) / 0.16f), rim = Mathf.Clamp01((0.98f - u) / 0.14f) * (1f - bed);
            // lugs: bars that run back from the middle, the right side half a pitch behind the left; six to a repeat, so the seam closes
            float phase = Mathf.Repeat(y / (float)h * 6f + u * 1.3f + (a > 0f ? 0.5f : 0f), 1f), lug = phase < 0.45f && u > 0.05f && u < 0.7f ? 1f : 0f;
            float deep = d == 0 ? 0f : d == 1 ? 0.35f : d == 2 ? 0.7f : 0.85f, alpha = d == 0 ? bed * (0.28f + 0.22f * noise) : bed * (0.42f + 0.14f * d + lug * deep * 0.3f) + rim * (d == 3 ? 0.55f : d == 2 ? 0.3f : 0.12f);
            float shade = d == 0 ? 0.92f : Mathf.Lerp(1f, d == 3 ? 0.5f : d == 2 ? 0.62f : 0.8f, bed * (0.45f + 0.55f * lug)) + rim * 0.1f; shade *= 0.94f + 0.12f * fine;
            byte s = (byte)(Mathf.Clamp01(shade) * 255f); px[y * col * 4 + d * col + x] = new Color32(s, s, s, (byte)(Mathf.Clamp01(alpha) * 255f));
        }
        print = new Texture2D(col * 4, h, TextureFormat.RGBA32, true) { name = "Tyre print", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
        print.SetPixels32(px); print.Apply(true, false); return print;
    }
}
