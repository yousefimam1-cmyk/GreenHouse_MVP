using UnityEngine;

/// <summary>
/// Shapes of the implements that have no finished model (fertiliser spreader, sprayer, roller, mulcher, mower, baler): three-point
/// frame, hopper, tank, rollers, guards and wheels where the real machine has them, in worn paint; merged, a few draw calls each.
/// The root is the hitch point, 0.75 m above the ground; the machine lies behind it (-z). Sprayer booms fold up when it is parked.
/// </summary>
public static class FarmImplements
{
    private const float G = -ImplementModel.HitchHeight;
    private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
    private static Material Steel => WorldPlaces.Dye(LookMat.Metal, 0.5f, 0.5f, 0.48f, 0.35f);
    private static Material Dark => WorldPlaces.SteelDark;
    private static Material Worn(float r, float g, float b) => WorldPlaces.Dye(LookMat.Metal, r, g, b, 0.35f);

    private static readonly Quaternion Across = Quaternion.Euler(0f, 0f, -90f);   // a cylinder along x
    private static void Bar(WorldMesh m, Vector3 a, Vector3 b, float t, Material mat) { Vector3 d = b - a; m.Box(a, V(t, d.magnitude, t), Quaternion.FromToRotation(Vector3.up, d), mat); }
    /// <summary>The three-point headstock every mounted machine has.</summary>
    private static void Stock(WorldMesh m, Material paint, float back)
    {
        Bar(m, V(-0.42f, -0.12f, 0f), V(-0.1f, 0.62f, -0.12f), 0.09f, paint); Bar(m, V(0.42f, -0.12f, 0f), V(0.1f, 0.62f, -0.12f), 0.09f, paint); m.Box(V(0f, 0.55f, -0.1f), V(0.3f, 0.12f, 0.1f), Quaternion.identity, paint);
        foreach (float s in new[] { -1f, 1f }) { m.Box(V(s * 0.42f, -0.2f, -back * 0.5f), V(0.09f, 0.1f, back), Quaternion.identity, paint); m.Cylinder(V(s * 0.42f - 0.09f, -0.12f, 0.04f), 0.035f, 0.18f, 8, Across, Steel); Bar(m, V(s * 0.1f, 0.6f, -0.12f), V(s * 0.36f, -0.12f, -back), 0.05f, paint); }
        m.Cylinder(V(0f, -0.02f, 0.02f), 0.05f, 0.45f, 10, Quaternion.Euler(-90f, 0f, 0f), Dark);   // drive shaft
    }
    private static void Wheel(WorldMesh m, float x, float z, float r, float w) { m.Cylinder(V(x - w * 0.5f, G + r, z), r, w, 18, Across, WorldPlaces.Rubber); m.Cylinder(V(x - w * 0.5f - 0.01f, G + r, z), r * 0.52f, w + 0.02f, 12, Across, Worn(0.78f, 0.7f, 0.5f)); m.Cylinder(V(x - w * 0.5f - 0.03f, G + r, z), r * 0.16f, w + 0.06f, 8, Across, Dark); }
    private static void Legs(WorldMesh m, float x, float z0, float z1) { foreach (float s in new[] { -x, x }) foreach (float z in new[] { z0, z1 }) { m.Box(V(s, G, z), V(0.05f, -G - 0.15f, 0.05f), Quaternion.identity, Dark); m.Box(V(s, G, z), V(0.16f, 0.02f, 0.16f), Quaternion.identity, Dark); } }
    private static void Hopper(WorldMesh m, Vector3 low, float w0, float d0, float w1, float d1, float h, Material mat)
    {
        Vector3[] a = { V(-w0, 0, -d0), V(w0, 0, -d0), V(w0, 0, d0), V(-w0, 0, d0) }, b = { V(-w1, h, -d1), V(w1, h, -d1), V(w1, h, d1), V(-w1, h, d1) };
        for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; Vector3 p = low + a[i] * 1f, q = low + a[j], r = low + b[j], s = low + b[i]; m.AddQuad(mat, p, s, r, q); m.AddQuad(mat, q, r, s, p); Bar(m, s, r, 0.05f, Dark); }
    }

    public static void Spreader(Transform root)
    {
        var m = new WorldMesh(); var paint = Worn(0.62f, 0.2f, 0.12f); var tub = Worn(0.72f, 0.7f, 0.62f); Stock(m, paint, 0.95f); Legs(m, 0.42f, -0.2f, -0.95f);
        Hopper(m, V(0f, -0.05f, -0.62f), 0.3f, 0.18f, 0.92f, 0.52f, 0.72f, tub); Hopper(m, V(0f, 0.67f, -0.62f), 0.92f, 0.52f, 0.92f, 0.52f, 0.22f, tub);
        m.Cone(V(0f, 0.55f, -0.62f), 0.72f, 0.24f, 14, WorldPlaces.Dye(LookMat.Sand, 0.84f, 0.82f, 0.76f));   // the load
        foreach (float s in new[] { -0.34f, 0.34f }) { m.Cylinder(V(s, -0.36f, -0.85f), 0.27f, 0.03f, 16, Quaternion.identity, Steel); for (int k = 0; k < 4; k++) m.Box(V(s, -0.33f, -0.85f), V(0.5f, 0.06f, 0.025f), Quaternion.Euler(0f, k * 45f, 0f), Steel); }
        m.Box(V(0f, -0.22f, -0.6f), V(0.5f, 0.16f, 0.4f), Quaternion.identity, Dark); m.Box(V(0f, -0.3f, -1.18f), V(1.5f, 0.28f, 0.03f), Quaternion.identity, paint); foreach (float s in new[] { -0.6f, 0.6f }) m.Box(V(s, -0.22f, -1.2f), V(0.14f, 0.09f, 0.03f), Quaternion.identity, WorldPlaces.Paint(0.6f, 0.05f, 0.04f));
        m.Emit(root, "Spreader", true);
    }

    public static void Sprayer(Transform root, float width)
    {
        var m = new WorldMesh(); var frame = Worn(0.2f, 0.36f, 0.24f); var tank = WorldPlaces.Paint(0.82f, 0.8f, 0.7f, 0.3f); Stock(m, frame, 1f); Legs(m, 0.42f, -0.2f, -1f);
        m.Cylinder(V(-0.62f, 0.3f, -0.55f), 0.46f, 1.24f, 20, Across, tank); foreach (float x in new[] { -0.4f, 0f, 0.4f }) m.Cylinder(V(x - 0.025f, 0.3f, -0.55f), 0.472f, 0.05f, 20, Across, frame);
        m.Cylinder(V(0f, 0.74f, -0.55f), 0.16f, 0.09f, 12, Quaternion.identity, Dark); m.Cylinder(V(0.62f, 0.3f, -0.55f), 0.16f, 0.02f, 12, Across, Dark); m.Box(V(-0.72f, -0.15f, -0.4f), V(0.18f, 0.32f, 0.26f), Quaternion.identity, WorldPlaces.Paint(0.75f, 0.74f, 0.68f, 0.4f)); m.Box(V(0.3f, -0.16f, -0.1f), V(0.26f, 0.24f, 0.24f), Quaternion.identity, Dark);
        foreach (float s in new[] { -0.55f, 0.55f }) m.Box(V(s, -0.4f, -1.08f), V(0.07f, 1.35f, 0.07f), Quaternion.identity, frame); m.Box(V(0f, 0.1f, -1.08f), V(1.2f, 0.07f, 0.07f), Quaternion.identity, frame); m.Box(V(0f, -0.3f, -1.1f), V(1.3f, 0.06f, 0.06f), Quaternion.identity, Steel);
        m.Emit(root, "Sprayer", true); float arm = width * 0.5f - 0.6f; var fold = root.gameObject.AddComponent<FoldingBooms>();
        for (int k = 0; k < 2; k++)
        {
            float s = k == 0 ? -1f : 1f, half = arm * 0.5f; Transform inner = null;
            for (int part = 0; part < 2; part++)
            {   // two sections a side: folded, the outer lies back on the inner and both stand up
                var pivot = new GameObject("Boom " + (k == 0 ? "L" : "R") + part).transform; pivot.SetParent(part == 0 ? root : inner, false); pivot.localPosition = part == 0 ? V(s * 0.6f, -0.27f, -1.12f) : V(s * half, 0f, 0f); var b = new WorldMesh(); float h0 = part == 0 ? 0.34f : 0.2f, h1 = part == 0 ? 0.2f : 0.05f;
                b.Box(V(s * half * 0.5f, 0f, 0f), V(half, 0.05f, 0.05f), Quaternion.identity, frame); Bar(b, V(0f, h0, 0f), V(s * half, h1, 0f), 0.04f, frame); b.Box(V(0f, -0.02f, 0f), V(0.09f, h0 + 0.06f, 0.09f), Quaternion.identity, Dark);
                for (float x = 0.2f; x < half - 0.3f; x += 0.8f) Bar(b, V(s * x, 0.02f, 0f), V(s * (x + 0.4f), Mathf.Lerp(h0, h1, (x + 0.4f) / half), 0f), 0.025f, frame);
                b.Box(V(s * half * 0.5f, -0.06f, -0.03f), V(half, 0.025f, 0.025f), Quaternion.identity, Dark); for (float x = 0.25f; x < half; x += 0.5f) b.Box(V(s * x, -0.14f, -0.03f), V(0.03f, 0.08f, 0.03f), Quaternion.identity, WorldPlaces.Paint(0.75f, 0.5f, 0.08f));
                b.Emit(pivot, "Boom", true); if (part == 0) { inner = pivot; if (k == 0) fold.left = pivot; else fold.right = pivot; } else if (k == 0) fold.leftTip = pivot; else fold.rightTip = pivot;
            }
        }
    }

    public static void Roller(Transform root, float width)
    {
        var m = new WorldMesh(); var paint = Worn(0.2f, 0.3f, 0.45f); float w = width - 0.2f; const float r = 0.27f; m.Box(V(0f, G + 0.62f, -1f), V(w + 0.3f, 0.12f, 0.14f), Quaternion.identity, paint); Bar(m, V(-0.35f, G + 0.68f, -1f), V(0f, 0f, 0.05f), 0.1f, paint); Bar(m, V(0.35f, G + 0.68f, -1f), V(0f, 0f, 0.05f), 0.1f, paint);
        foreach (float s in new[] { -1f, 1f }) m.Box(V(s * (w * 0.5f + 0.08f), G + 0.16f, -1f), V(0.06f, 0.5f, 0.24f), Quaternion.identity, paint);
        m.Cylinder(V(-w * 0.5f, G + r, -1f), r * 0.82f, w, 20, Across, Dark); int n = Mathf.RoundToInt(w / 0.14f); for (int i = 0; i < n; i++) m.Cylinder(V(-w * 0.5f + i * 0.14f, G + r, -1f), r, 0.06f, 20, Across, Steel);
        m.Box(V(0f, G + 0.74f, -1f), V(w * 0.6f, 0.16f, 0.3f), Quaternion.identity, WorldPlaces.Concrete); m.Emit(root, "Roller", true);   // ballast blocks
    }

    public static void Mulcher(Transform root, float width)
    {
        var m = new WorldMesh(); var paint = Worn(0.2f, 0.42f, 0.2f); float w = width; Stock(m, paint, 0.45f); float z = -0.85f; System.Func<float, float, float, Vector3> P = (x, y, dz) => V(x, G + y, z + dz);
        // a bent hood: top, sloped front and back, side plates with skids
        float a = -w * 0.5f, b = w * 0.5f; m.AddQuad(paint, P(a, 0.62f, -0.2f), P(a, 0.62f, 0.25f), P(b, 0.62f, 0.25f), P(b, 0.62f, -0.2f)); m.AddQuad(paint, P(b, 0.62f, 0.25f), P(a, 0.62f, 0.25f), P(a, 0.3f, 0.48f), P(b, 0.3f, 0.48f)); m.AddQuad(paint, P(a, 0.62f, -0.2f), P(b, 0.62f, -0.2f), P(b, 0.22f, -0.5f), P(a, 0.22f, -0.5f));
        foreach (float s in new[] { a, b }) { m.Box(P(s, 0.1f, 0f), V(0.05f, 0.5f, 0.9f), Quaternion.identity, paint); m.Box(P(s, 0.02f, 0f), V(0.1f, 0.08f, 0.95f), Quaternion.identity, Dark); }
        m.Cylinder(P(a, 0.3f, 0f), 0.16f, w, 14, Across, Dark); m.Cylinder(P(a, 0.12f, -0.62f), 0.1f, w, 14, Across, Steel); for (float x = a + 0.1f; x < b; x += 0.16f) m.Box(P(x, 0.08f, 0.5f), V(0.13f, 0.26f, 0.02f), Quaternion.identity, WorldPlaces.Rubber);
        m.Box(P(0f, 0.6f, 0.05f), V(0.42f, 0.24f, 0.4f), Quaternion.identity, Dark); m.Box(P(b - 0.02f, 0.25f, 0.05f), V(0.12f, 0.42f, 0.5f), Quaternion.identity, Dark); m.Emit(root, "Mulcher", true);
    }

    public static void Mower(Transform root, float width)
    {
        var m = new WorldMesh(); var paint = Worn(0.68f, 0.28f, 0.1f); Stock(m, paint, 0.5f); float z = -0.75f; int n = Mathf.Max(3, Mathf.RoundToInt(width / 0.45f)); float a = -width * 0.5f, step = width / n;
        m.Box(V(0f, G + 0.1f, z), V(width, 0.07f, 0.34f), Quaternion.identity, Dark); for (int i = 0; i < n; i++) { float x = a + (i + 0.5f) * step; m.Cylinder(V(x, G + 0.17f, z), step * 0.46f, 0.03f, 16, Quaternion.identity, Steel); m.Cone(V(x, G + 0.2f, z), step * 0.3f, 0.09f, 12, paint, step * 0.12f); m.Box(V(x, G + 0.13f, z), V(step * 1.02f, 0.012f, 0.05f), Quaternion.Euler(0f, i * 47f, 0f), Steel); }
        m.Box(V(0f, G + 0.62f, z - 0.05f), V(width + 0.1f, 0.05f, 0.5f), Quaternion.identity, paint); foreach (float dz in new[] { 0.42f, -0.52f }) m.Box(V(0f, G + 0.26f, z + dz * 0.95f), V(width + 0.1f, 0.38f, 0.015f), Quaternion.Euler(dz > 0f ? 12f : -12f, 0f, 0f), WorldPlaces.Dye(LookMat.Linen, 0.62f, 0.28f, 0.12f)); m.Box(V(0f, G + 0.66f, z), V(0.36f, 0.28f, 0.4f), Quaternion.identity, Dark);
        m.Emit(root, "Mower", true);
    }

    /// <summary>A small trailed harvester: cutter bar with fingers, a slatted reel, the threshing box behind and a grain tank with its spout.</summary>
    public static void Harvester(Transform root, float width)
    {
        var m = new WorldMesh(); var paint = Worn(0.2f, 0.4f, 0.22f); var trim = Worn(0.74f, 0.55f, 0.14f); float w = width; Stock(m, paint, 0.5f); System.Func<float, float, float, Vector3> P = (x, y, z) => V(x, G + y, z);
        m.Box(P(0f, 0.12f, -0.75f), V(w, 0.05f, 0.75f), Quaternion.identity, Dark); m.Box(P(0f, 0.14f, -1.14f), V(w, 0.62f, 0.05f), Quaternion.identity, paint); foreach (float s in new[] { -0.5f, 0.5f }) { m.Box(P(s * w, 0.1f, -0.72f), V(0.05f, 0.55f, 0.9f), Quaternion.identity, paint); m.Cone(P(s * w, 0.1f, -0.2f), 0.09f, 0.4f, 8, trim, 0.02f); }
        for (float x = -w * 0.5f + 0.06f; x < w * 0.5f; x += 0.11f) m.Box(P(x, 0.1f, -0.32f), V(0.025f, 0.03f, 0.16f), Quaternion.identity, Steel); m.Cylinder(P(-w * 0.5f, 0.3f, -0.92f), 0.13f, w, 14, Across, Steel); for (int i = 0; i < 16; i++) m.Box(P(-w * 0.5f + (i + 0.5f) * w / 16f, 0.28f, -0.92f), V(0.03f, 0.3f, 0.3f), Quaternion.Euler(0f, i < 8 ? 25f : -25f, 0f), Steel);
        m.Cylinder(P(-w * 0.5f, 0.68f, -0.52f), 0.04f, w, 10, Across, Dark); for (int k = 0; k < 5; k++) { float a = k * 1.2566f; Vector3 o = V(0f, Mathf.Sin(a) * 0.32f, Mathf.Cos(a) * 0.32f); m.Box(P(0f, 0.68f, -0.52f) + o, V(w * 0.97f, 0.05f, 0.03f), Quaternion.identity, trim); foreach (float s in new[] { -0.48f, 0f, 0.48f }) Bar(m, P(s * w, 0.68f, -0.52f), P(s * w, 0.68f, -0.52f) + o, 0.03f, Dark); for (float x = -w * 0.45f; x < w * 0.46f; x += 0.3f) m.Box(P(x, 0.55f, -0.52f) + o, V(0.012f, 0.14f, 0.012f), Quaternion.identity, Dark); }
        m.Box(P(0f, 0.42f, -1.95f), V(1.25f, 0.95f, 1.55f), Quaternion.identity, paint); m.Box(P(0f, 0.6f, -1.95f), V(1.28f, 0.1f, 1.5f), Quaternion.identity, trim); Hopper(m, P(0f, 1.37f, -1.85f), 0.42f, 0.42f, 0.66f, 0.66f, 0.55f, paint); m.Cone(P(0f, 1.7f, -1.85f), 0.5f, 0.2f, 12, WorldPlaces.Hay);
        Bar(m, P(0.6f, 1.35f, -1.6f), P(1.35f, 2f, -1.5f), 0.16f, trim); m.Box(P(0f, 0.5f, -2.82f), V(1.05f, 0.5f, 0.2f), Quaternion.Euler(-25f, 0f, 0f), Dark); foreach (float s in new[] { -0.82f, 0.82f }) Wheel(m, s, -2.05f, 0.4f, 0.26f); foreach (float s in new[] { -0.45f, 0.45f }) m.Box(P(s, 1.05f, -2.74f), V(0.14f, 0.09f, 0.03f), Quaternion.identity, WorldPlaces.Paint(0.6f, 0.05f, 0.04f));
        m.Emit(root, "Harvester", true);
    }

    public static void Baler(Transform root)
    {
        var m = new WorldMesh(); var paint = Worn(0.72f, 0.5f, 0.1f); Bar(m, V(-0.3f, -0.2f, -1.1f), V(0f, 0f, 0.05f), 0.12f, Dark); Bar(m, V(0.3f, -0.2f, -1.1f), V(0f, 0f, 0.05f), 0.12f, Dark); m.Cylinder(V(0f, 0.02f, -1.1f), 0.05f, 1.1f, 10, Quaternion.Euler(90f, 0f, 0f), Dark);
        m.Box(V(0f, -0.3f, -2f), V(1.7f, 0.2f, 1.9f), Quaternion.identity, Dark); m.Cylinder(V(-0.62f, 0.5f, -2.05f), 0.86f, 1.24f, 26, Across, paint); foreach (float s in new[] { -0.66f, 0.62f }) { m.Cylinder(V(s, 0.5f, -2.05f), 0.9f, 0.05f, 26, Across, Dark); m.Cylinder(V(s - 0.02f, 0.5f, -2.05f), 0.3f, 0.09f, 14, Across, Steel); }
        m.Box(V(0f, 0.3f, -1.25f), V(1.3f, 0.75f, 0.5f), Quaternion.Euler(-18f, 0f, 0f), paint); m.Box(V(0.7f, 0.35f, -1.35f), V(0.2f, 0.55f, 0.7f), Quaternion.identity, paint);
        m.Cylinder(V(-0.8f, G + 0.24f, -1.15f), 0.16f, 1.6f, 14, Across, Steel); for (int i = 0; i < 12; i++) for (int k = 0; k < 5; k++) m.Box(V(-0.74f + i * 0.135f, G + 0.24f, -1.15f), V(0.015f, 0.27f, 0.015f), Quaternion.Euler(k * 72f + i * 20f, 0f, 0f), Dark);
        foreach (float s in new[] { -0.95f, 0.95f }) Wheel(m, s, -2.1f, 0.42f, 0.28f); foreach (float s in new[] { -0.5f, 0.5f }) m.Box(V(s, 0.1f, -2.98f), V(0.16f, 0.1f, 0.03f), Quaternion.identity, WorldPlaces.Paint(0.6f, 0.05f, 0.04f)); m.Emit(root, "Baler", true);
    }
}

/// <summary>Sprayer booms: out while the machine works on the tractor, up against the frame when it is folded or parked.</summary>
public class FoldingBooms : MonoBehaviour
{
    public Transform left, right, leftTip, rightTip; private float fold = 1f; private ParkedImplement parked;
    private void Start() => Pose();
    private void LateUpdate()
    {
        if (parked == null) parked = GetComponent<ParkedImplement>(); var t = Tractor.Instance;
        bool away = parked != null && parked.Parked || t == null || t.ActiveImplement != Implement.Sprayer || t.ImplementFolded || !t.ImplementLowered; float goal = away ? 1f : 0f;
        if (Mathf.Abs(fold - goal) < 1e-3f) return; fold = Mathf.MoveTowards(fold, goal, Time.deltaTime * 0.6f); Pose();
    }
    private void Pose() { if (leftTip != null) { leftTip.localRotation = Quaternion.Euler(0f, 174f * fold, 0f); rightTip.localRotation = Quaternion.Euler(0f, -174f * fold, 0f); } float a = 82f * (fold * fold * (3f - 2f * fold)); if (left != null) left.localRotation = Quaternion.Euler(0f, 0f, -a); if (right != null) right.localRotation = Quaternion.Euler(0f, 0f, a); }
}
