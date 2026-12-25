using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A flock of small birds wheeling over a place: one mesh, two triangles a wing.</summary>
public class BirdFlock : MonoBehaviour
{
    private const int Birds = 18; private Mesh mesh; private readonly Vector3[] v = new Vector3[Birds * 6]; private float t; private int seed; private float high;

    public static BirdFlock Create(Transform parent, Vector3 at, float height, int seed)
    {
        var go = new GameObject("Birds"); go.transform.SetParent(parent, false); go.transform.position = at + Vector3.up * height;
        var f = go.AddComponent<BirdFlock>(); f.seed = seed; f.high = height; f.t = seed * 3.1f; var idx = new int[Birds * 12];
        for (int i = 0; i < Birds; i++) for (int w = 0; w < 2; w++) { int a = i * 6 + w * 3, k = i * 12 + w * 6; idx[k] = a; idx[k + 1] = a + 1; idx[k + 2] = a + 2; idx[k + 3] = a; idx[k + 4] = a + 2; idx[k + 5] = a + 1; }
        f.mesh = new Mesh { name = "Birds" }; f.Shape(); f.mesh.triangles = idx; f.mesh.bounds = new Bounds(Vector3.zero, new Vector3(90f, 30f, 90f)); go.AddComponent<MeshFilter>().sharedMesh = f.mesh;
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = WorldMesh.Mat(new Color(0.62f, 0.62f, 0.64f), 0.05f); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return f;
    }
    private void OnDestroy() { if (mesh != null) Destroy(mesh); }
    private void Shape()
    {
        for (int i = 0; i < Birds; i++)
        {
            float o = i * 0.137f, a = t * 0.42f + o, r = 16f + 8f * Mathf.Sin(t * 0.13f + seed) + (i * 7 % 5) * 1.3f; Vector3 p = new Vector3(Mathf.Sin(a) * r, Mathf.Sin(t * 0.5f + i) * 1.2f + (i % 4) * 0.8f, Mathf.Cos(a) * r * 0.8f), f = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a) * 0.8f).normalized, s = new Vector3(f.z, 0f, -f.x);
            float flap = Mathf.Sin(t * 11f + i * 1.7f) * 0.22f; int k = i * 6;
            v[k] = p + f * 0.17f; v[k + 1] = p + s * 0.34f + Vector3.up * flap - f * 0.05f; v[k + 2] = p - f * 0.2f; v[k + 3] = p + f * 0.17f; v[k + 4] = p - f * 0.2f; v[k + 5] = p - s * 0.34f + Vector3.up * flap - f * 0.05f;
        }
        mesh.vertices = v;
    }
    private void Update() { t += Time.deltaTime; Shape(); }
}
