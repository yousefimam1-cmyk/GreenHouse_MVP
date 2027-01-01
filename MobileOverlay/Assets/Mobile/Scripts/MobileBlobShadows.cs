#if MAZRAA_URP
using System.Collections.Generic;
using UnityEngine;

/// <summary>Soft blobs under people, animals and vehicles when real shadows are off: one instanced draw.</summary>
public class MobileBlobShadows : MonoBehaviour
{
    private const float Range = 45f;
    private struct Caster { public Transform t; public Vector2 size; public float foot; }
    private readonly List<Caster> casters = new List<Caster>();
    private Matrix4x4[] matrices;
    private Material material;
    private Mesh quad;
    private float refresh;
    public int Drawn { get; private set; }

    private void Start()
    {
        var src = Resources.Load<Material>("Mobile/MobileBlob");
        if (src == null || src.shader == null || !src.shader.isSupported) { enabled = false; return; }
        material = src;
        quad = new Mesh { name = "Blob quad" };
        quad.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) };
        quad.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
        quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        quad.RecalculateBounds();
        matrices = new Matrix4x4[MobileTier.LimitsOf(MobileTier.Low).maxBlobs];
    }

    private void Collect()
    {
        casters.Clear();
        foreach (var v in FindObjectsByType<Vehicle>(FindObjectsSortMode.None)) Add(v.transform, v.GetComponentsInChildren<MeshRenderer>());
        foreach (var s in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) Add(s.transform, new Renderer[] { s });
    }

    private void Add(Transform t, Renderer[] rs)
    {
        if (rs.Length == 0) return;
        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        float across = Mathf.Min(b.size.x, b.size.z), along = Mathf.Max(b.size.x, b.size.z);
        if (along < 0.15f || along > 14f) return;
        // a standing person's arms make the box too wide; a turned vehicle's box is wider than the vehicle
        casters.Add(new Caster { t = t, size = new Vector2(Mathf.Min(across, along * 0.75f), along) * 1.05f, foot = b.min.y - t.position.y });
    }

    private void LateUpdate()
    {
        Drawn = 0;
        if (MobileLook.ShadowsOn || material == null) return;
        refresh -= Time.unscaledDeltaTime;
        if (refresh <= 0f) { refresh = 3f; Collect(); }
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 at = cam.transform.position;
        for (int i = 0; i < casters.Count && Drawn < matrices.Length; i++)
        {
            var c = casters[i];
            if (c.t == null || !c.t.gameObject.activeInHierarchy) continue;
            Vector3 p = c.t.position;
            if ((p - at).sqrMagnitude > Range * Range) continue;
            p.y += c.foot + 0.03f;
            Vector3 fwd = c.t.forward; fwd.y = 0f;
            var rot = fwd.sqrMagnitude > 0.01f ? Quaternion.LookRotation(fwd) : Quaternion.identity;
            matrices[Drawn++] = Matrix4x4.TRS(p, rot, new Vector3(c.size.x, 1f, c.size.y));
        }
        if (Drawn == 0) return;
        var rp = new RenderParams(material) { worldBounds = new Bounds(at, Vector3.one * Range * 2f), shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false };
        Graphics.RenderMeshInstanced(rp, quad, 0, matrices, Drawn);
    }

    private void OnDestroy() { if (quad != null) Destroy(quad); }
}
#endif
