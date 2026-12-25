using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The marks your wheels leave on sand, soil and gravel (none on asphalt): two soft dark lines behind the vehicle you drive.
/// One mesh, a ring of Max pieces: the oldest one gives way to the newest, about 600 m of driving stay. A few vertices are
/// written per 0.7 m, nothing while you stand. Uses the soft edge material (GroundEdge); without it there are no marks.
/// </summary>
[MazraaSystem(77)]
public class TyreMarks : MonoBehaviour
{
    public const int Max = 900, PerPiece = 12;
    public const float Step = 0.7f, HalfWidth = 0.2f, Lift = 0.03f;
    public int Pieces { get; private set; }

    private readonly Vector3[] v = new Vector3[Max * PerPiece];
    private readonly Vector2[] uv = new Vector2[Max * PerPiece];
    private Mesh mesh; private GameObject go; private int head; private float run;
    private Vehicle last; private Vector3 at; private Vector3 lastSide; private bool drawing;

    private void OnEnable() { GameEvents.RegionChanged += OnRegion; GameEvents.NewGameStarted += Clear; }
    private void OnDisable() { GameEvents.RegionChanged -= OnRegion; GameEvents.NewGameStarted -= Clear; }
    private void OnRegion(string id) { if (go != null) Destroy(go); go = null; mesh = null; Clear(); }

    public void Clear()
    {
        System.Array.Clear(v, 0, v.Length); head = 0; Pieces = 0; drawing = false; last = null;
        if (mesh != null) mesh.vertices = v;
    }

    /// <summary>Ground that takes a mark.</summary>
    public static bool Soft(DriveSurface s) => s == DriveSurface.Sand || s == DriveSurface.Field || s == DriveSurface.WetField || s == DriveSurface.DirtRoad;

    private void LateUpdate()
    {
        var car = Vehicle.Current;
        if (car == null) { last = null; drawing = false; return; }
        Transform t = car.transform; Vector3 p = t.position - t.forward * (car.BodyHalfExtents.z * 0.5f);
        if (car != last) { last = car; at = p; drawing = false; return; }
        Vector3 d = p - at; d.y = 0f; float len = d.magnitude;
        if (len < Step) return;
        if (len > 6f || !Soft(DriveSurfaces.At(p))) { at = p; drawing = false; return; }   // moved by a jump, or on a hard road
        Vector3 f = d * (1f / len), side = new Vector3(f.z, 0f, -f.x) * (car.BodyHalfExtents.x * 0.8f);
        if (!drawing) { lastSide = side; drawing = true; }
        if (go == null && !Build()) return;
        for (int k = 0; k < 2; k++)
        {
            float s = k == 0 ? -1f : 1f, e = HalfWidth / Mathf.Max(0.2f, car.BodyHalfExtents.x * 0.8f); int i = head * PerPiece + k * 6;
            Vector3 a = at + lastSide * s, b = p + side * s;
            float ya = global::Build.GroundY(a) + Lift, yb = global::Build.GroundY(b) + Lift; a.y = ya; b.y = yb;
            v[i] = a - lastSide * e; v[i + 1] = a; v[i + 2] = a + lastSide * e; v[i + 3] = b - side * e; v[i + 4] = b; v[i + 5] = b + side * e;
            float r0 = run / GroundEdge.Repeat, r1 = (run + len) / GroundEdge.Repeat;
            uv[i] = new Vector2(1f, r0); uv[i + 1] = new Vector2(0.1f, r0); uv[i + 2] = new Vector2(1f, r0); uv[i + 3] = new Vector2(1f, r1); uv[i + 4] = new Vector2(0.1f, r1); uv[i + 5] = new Vector2(1f, r1);
        }
        head = (head + 1) % Max; Pieces = Mathf.Min(Max, Pieces + 1); run = (run + len) % (GroundEdge.Repeat * 64f);
        at = p; lastSide = side;
        mesh.vertices = v; mesh.uv = uv;
    }

    private bool Build()
    {
        var mat = GroundEdge.Mat(Regions.CurrentId == "nile_delta" ? new Color(0.2f, 0.16f, 0.12f, 0.62f) : new Color(0.44f, 0.34f, 0.24f, 0.6f));
        if (mat == null) return false;
        mesh = new Mesh { name = "Tyre marks" };
        var t = new int[Max * 24]; var n = new Vector3[v.Length]; for (int i = 0; i < n.Length; i++) n[i] = Vector3.up;
        for (int i = 0, o = 0; i < Max * 2; i++) for (int q = 0; q < 2; q++)
        {   // each half of a line: from the dark middle to nothing, facing up
            int a = i * 6 + q; t[o++] = a; t[o++] = a + 3; t[o++] = a + 4; t[o++] = a; t[o++] = a + 4; t[o++] = a + 1;
        }
        mesh.vertices = v; mesh.uv = uv; mesh.normals = n; mesh.triangles = t; mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 12000f);
        go = new GameObject("Tyre marks"); go.transform.SetParent(transform, false); go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = true;
        return true;
    }
}
