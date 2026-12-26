#if UNITY_5_3_OR_NEWER
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Scenarios "solid" and "solid_delta": everything drawn between knee and head height on the farm, in every place and along the roads must have a solid collider.</summary>
public partial class SladePlaytest
{
    private readonly Dictionary<int, Vector3[]> meshPoints = new Dictionary<int, Vector3[]>(); private readonly Dictionary<int, int[]> meshTris = new Dictionary<int, int[]>();
    private readonly HashSet<string> closed = new HashSet<string>();
    private readonly Collider[] solids = new Collider[32];

    /// <summary>The points of a mesh, also of one the build keeps only on the graphics card.</summary>
    private bool Shape(Mesh m, out Vector3[] v, out int[] t)
    {
        int id = m.GetInstanceID(); if (meshPoints.TryGetValue(id, out v)) { t = meshTris[id]; return v != null; }
        v = null; t = null;
        try
        {
            if (m.isReadable) { v = m.vertices; var l = new List<int>(); for (int s = 0; s < m.subMeshCount; s++) l.AddRange(m.GetTriangles(s)); t = l.ToArray(); }
            else
            {
                int stream = m.GetVertexAttributeStream(VertexAttribute.Position), off = m.GetVertexAttributeOffset(VertexAttribute.Position), stride = m.GetVertexBufferStride(stream), n = m.vertexCount; var f = m.GetVertexAttributeFormat(VertexAttribute.Position);
                var raw = new byte[n * stride]; using (var b = m.GetVertexBuffer(stream)) b.GetData(raw); v = new Vector3[n];
                for (int i = 0; i < n; i++) { int o = i * stride + off; v[i] = f == VertexAttributeFormat.Float16 ? new Vector3(Mathf.HalfToFloat(BitConverter.ToUInt16(raw, o)), Mathf.HalfToFloat(BitConverter.ToUInt16(raw, o + 2)), Mathf.HalfToFloat(BitConverter.ToUInt16(raw, o + 4))) : new Vector3(BitConverter.ToSingle(raw, o), BitConverter.ToSingle(raw, o + 4), BitConverter.ToSingle(raw, o + 8)); }
                var l = new List<int>(); using (var ib = m.GetIndexBuffer())
                {
                    bool wide = m.indexFormat == IndexFormat.UInt32; var ri = new byte[ib.count * ib.stride]; ib.GetData(ri);
                    for (int s = 0; s < m.subMeshCount; s++) { int a = (int)m.GetIndexStart(s), c = (int)m.GetIndexCount(s), bv = (int)m.GetBaseVertex(s); for (int i = a; i < a + c; i++) l.Add(bv + (wide ? (int)BitConverter.ToUInt32(ri, i * 4) : BitConverter.ToUInt16(ri, i * 2))); }
                }
                t = l.ToArray();
            }
        }
        catch (Exception e) { closed.Add(m.name + " (" + e.GetType().Name + ")"); v = null; }
        meshPoints[id] = v; meshTris[id] = t; return v != null;
    }

    private static readonly string[] Soft = { "leaves", "leaf", "grass", "frond", "foliage", "crop", "water", "smoke", "decal", "glow", "particle", "shadow", "fx" };
    private static bool IsSoft(Renderer r) { string n = (r.name + " " + (r.sharedMaterial != null ? r.sharedMaterial.name : "") + " " + (r.sharedMaterial != null && r.sharedMaterial.shader != null ? r.sharedMaterial.shader.name : "")).ToLowerInvariant(); foreach (var s in Soft) if (n.Contains(s)) return true; return false; }

    private bool SolidAt(Vector3 p, float room)
    {
        if (OpenWorld.Instance.WaterDepth(p) > 0.9f) return true;   // nobody walks there
        int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.95f, p + Vector3.up * 1.3f, room, solids, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!(solids[i] is TerrainCollider) && !Own(solids[i].transform)) return true;
        return false;
    }

    private static string KindOf(Transform t)
    {
        var l = new List<string>(); for (; t != null; t = t.parent) l.Add(t.name); l.Reverse(); if (l.Count > 1 && l[0] == "OpenWorld") l.RemoveAt(0);
        return string.Join("/", l.Take(4).Concat(l.Skip(Mathf.Max(4, l.Count - 1))).ToArray());
    }

    private void ScanAround(SolidScan scan, Vector3 c, float radius)
    {
        Physics.SyncTransforms(); var lower = new HashSet<Renderer>(); foreach (var g in FindObjectsByType<LODGroup>(FindObjectsSortMode.None)) { var l = g.GetLODs(); for (int i = 1; i < l.Length; i++) foreach (var r in l[i].renderers) if (r != null) lower.Add(r); if (l.Length > 0) foreach (var r in l[0].renderers) if (r != null) lower.Remove(r); }
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || lower.Contains(r) || IsSoft(r)) continue; var b = r.bounds; if (Flat(b.ClosestPoint(c), c) > radius || r.GetComponentInParent<Canvas>() != null || r.GetComponent<TMPro.TMP_Text>() != null) continue;
            if (Own(r.transform) || r.GetComponentInParent<Animator>() != null) continue;
            if (r.transform.root.name.StartsWith("Far") || r.transform.parent != null && r.transform.parent.name == "Far trees") continue;
            var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue; Vector3[] v; int[] t; if (!Shape(mf.sharedMesh, out v, out t)) continue;
            var w = new Vector3[v.Length]; bool batched = r.isPartOfStaticBatch; var mx = r.transform.localToWorldMatrix; for (int i = 0; i < v.Length; i++) w[i] = batched ? v[i] : mx.MultiplyPoint3x4(v[i]);
            int from = 0, count = t.Length; if (batched) { from = (int)mf.sharedMesh.GetIndexStart(r.subMeshStartIndex); count = (int)mf.sharedMesh.GetIndexCount(r.subMeshStartIndex); }
            scan.Add(KindOf(r.transform) + " [" + (r.sharedMaterial != null ? r.sharedMaterial.name : "-") + "]", w, t, from, count, c, radius);
        }
    }

    private IEnumerator SolidBody()
    {
        Fast(); var w = OpenWorld.Instance; var scan = new SolidScan { ground = p => w.TerrainY(p), solid = p => SolidAt(p, 0.36f), beside = p => SolidAt(p, 0.62f) }; var spots = new List<KeyValuePair<string, Vector4>>();
        Vector3 start = Body.position; for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) spots.Add(new KeyValuePair<string, Vector4>("farm", new Vector4(w.Layout.Pois[w.Layout.FarmPoi].pos.x + x * 60f, 0f, w.Layout.Pois[w.Layout.FarmPoi].pos.z + z * 60f, 45f)));
        foreach (var p in w.Layout.Pois) if (p.kind != PoiKind.Farm) spots.Add(new KeyValuePair<string, Vector4>(p.id, new Vector4(p.pos.x, 0f, p.pos.z, Mathf.Clamp(p.radius + 12f, 30f, 110f))));
        foreach (var s in WorldPlan.Bases(w.Layout.Delta)) { var q = w.SpotPos(s); spots.Add(new KeyValuePair<string, Vector4>("base " + s.id, new Vector4(q.x, 0f, q.z, 30f))); }
        foreach (var s in WorldPlan.Secrets(w.Layout.Delta)) { var q = w.SpotPos(s); spots.Add(new KeyValuePair<string, Vector4>("secret " + s.id, new Vector4(q.x, 0f, q.z, 30f))); }
        foreach (var r in w.Layout.Roads) if (!r.inCore && !r.ferry) for (int i = 12; i < r.path.Count; i += Mathf.Max(12, r.path.Count / 3)) spots.Add(new KeyValuePair<string, Vector4>("road " + r.name, new Vector4(r.path[i].x, 0f, r.path[i].z, 60f)));
        var text = new StringBuilder(); int before = 0; float t0 = Time.realtimeSinceStartup;
        foreach (var s in spots)
        {
            if (Time.realtimeSinceStartup - t0 > 2400f) { Note("out of time at " + s.Key); break; }
            Vector3 c = new Vector3(s.Value.x, 0f, s.Value.z); c.y = w.TerrainY(c); Put(c); w.StreamNow(c); yield return Frames(3); yield return Game(0.6f);
            ScanAround(scan, c, s.Value.w); int n = scan.misses.Count - before; if (n > 0) text.Append("== ").Append(s.Key).Append(": ").Append(n).Append('\n'); for (int i = before; i < scan.misses.Count; i++) text.Append(scan.misses[i]).Append('\n'); before = scan.misses.Count; yield return null;
        }
        System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "solid_misses.txt"), text.ToString());
        Note(spots.Count + " spots, " + scan.seen + " meshes at body height, " + scan.misses.Count + " places to walk through" + (closed.Count > 0 ? "; unreadable: " + string.Join(", ", closed.Take(10).ToArray()) : ""));
        foreach (var g in scan.misses.GroupBy(m => m.kind.Split('[')[0]).OrderByDescending(g => g.Count()).Take(40)) Note(g.Count() + " x " + g.Key);
        Expect(scan.misses.Count == 0, scan.misses.Count + " things that look solid are not"); Put(start); yield return Game(1f);
    }
}
#endif
