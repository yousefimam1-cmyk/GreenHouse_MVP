// Stand-ins for the Unity API used by free building (same signatures as Unity 6).
using System;
using System.Collections.Generic;
using System.Linq;
namespace UnityEngine
{
    public partial class Mesh
    {
        public Vector4[] tangents = new Vector4[0];
        public void SetTangents(List<Vector4> t) => tangents = t.ToArray();
        public void Clear() { vertices = new Vector3[0]; normals = new Vector3[0]; uv = new Vector2[0]; triangles = new int[0]; tangents = new Vector4[0]; }
    }
    public static class GUIUtility { public static string systemCopyBuffer = ""; }
    public static partial class Physics
    {
        public static int OverlapBoxNonAlloc(Vector3 center, Vector3 halfExtents, Collider[] results, Quaternion orientation, int mask, QueryTriggerInteraction q)
        {   // box colliders only
            var box = new FakePhysics.Box { c = center, ax = new[] { orientation * Vector3.right, orientation * Vector3.up, orientation * Vector3.forward }, e = new[] { halfExtents.x, halfExtents.y, halfExtents.z } };
            int n = 0;
            foreach (var g in FakeEngine.Objects)
            {
                if (g.destroyed || !g.activeInHierarchy || (mask & (1 << g.layer)) == 0) continue;
                foreach (var col in g.components.OfType<BoxCollider>())
                    if (!col.destroyed && col.enabled && !col.isTrigger && n < results.Length && FakePhysics.Overlap(box, FakePhysics.Of(col, Vector3.zero))) results[n++] = col;
            }
            return n;
        }
    }
}
