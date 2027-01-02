using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A finished model standing in a place instead of generated boxes: "m:Group/Name" = our own models (MazraaModels),
/// "v:id" = a parked vehicle of the vehicle catalogue, "t:TreeType" = a tree with LODs. x / z = the middle of its footprint
/// in the place's frame, size = width to scale it to (houses), height (trees), 0 = as made.
/// </summary>
public struct PlaceModel
{
    public string id; public float x, y, z, yaw, size; public Color tint;
    /// <summary>Width of a street front against its own 9 m (0 = as it is).</summary>
    public float wide;
    /// <summary>Height of a wall piece against its own 2 m (0 = as it is).</summary>
    public float high;

    /// <summary>Is it in this build? (headless tests and stripped builds fall back to the generated shapes)</summary>
    public static bool Has(string id)
    {
        if (id.StartsWith("m:")) return MazraaModels.Has(id.Substring(2));
        if (id.StartsWith("v:")) { var d = VehicleCatalogue.Find(id.Substring(2)); return d != null && VehicleModel.Exists(d.model); }
        return id.StartsWith("t:") && LookLibrary.IsTextured(LookMat.LeavesSidr);
    }

    public GameObject Spawn(Transform parent)
    {
        GameObject go = null; string n = id.Substring(2); Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
        if (id.StartsWith("t:"))
        {
            var type = (TreeType)System.Enum.Parse(typeof(TreeType), n);
            go = Vegetation.PlaceTree(Vector3.zero, type, Mathf.RoundToInt(x * 7f + z * 13f) + 1000, parent, false);
            if (go == null) return null;
            go.transform.localPosition = new Vector3(x, y, z);
            if (size > 0f) go.transform.localScale = Vector3.one * (size / 5.2f);
            return go;
        }
        if (id.StartsWith("v:"))
        {
            var d = VehicleCatalogue.Find(n); var t = d != null ? TrafficVehicle.Create(parent, d) : null;
            if (t == null) return null;
            t.transform.localPosition = new Vector3(x, y, z); t.transform.localRotation = rot;
            if (t.GetComponentInChildren<Collider>() == null) { t.gameObject.layer = DesertProps.PropLayer; var box = t.gameObject.AddComponent<BoxCollider>(); box.center = new Vector3(0f, d.height * 0.5f + 0.05f, 0f); box.size = new Vector3(d.width, d.height - 0.1f, d.length); }
            return t.gameObject;
        }
        go = new GameObject(n); go.transform.SetParent(parent, false);
        var m = MazraaModels.Spawn(n, go.transform);
        if (m == null) { Object.Destroy(go); return null; }
        var house = Houses.Find(n);
        if (n.StartsWith("House/"))
        {   // stands by its own origin, size = its scale
            Houses.Levels(m); if (tint.a > 0f) MazraaModels.Tint(go, tint); if (house != null) Houses.Extras(go.transform, house); go.transform.localScale = new Vector3(wide > 0f ? wide : 1f, high > 0f ? high : 1f, 1f) * (size > 0f ? size : 1f);
            go.transform.localPosition = new Vector3(x, y, z); go.transform.localRotation = rot; return go;
        }
        // the models' origins are at their first room: bring the footprint's middle to x / z
        Bounds b = LocalBounds(go.transform);
        float k = size > 0f && b.size.x > 0.1f ? Mathf.Clamp(size / b.size.x, 0.82f, 1.6f) : 1f;
        m.transform.localPosition -= new Vector3(b.center.x, 0f, b.center.z);
        if (n == MazraaModels.Zir) MazraaModels.TintZir(go, x, z); else if (tint.a > 0f) MazraaModels.Tint(go, tint);
        WorldSolids.Dress(go, n, b); go.transform.localScale = Vector3.one * k;
        go.transform.localPosition = new Vector3(x, y, z); go.transform.localRotation = rot;
        return go;
    }

    /// <summary>Bounds of everything under t in t's own frame (t must not be turned or scaled yet).</summary>
    public static Bounds LocalBounds(Transform t)
    {
        bool any = false; var b = new Bounds();
        foreach (var f in t.GetComponentsInChildren<MeshFilter>(true))
        {
            if (f.sharedMesh == null) continue;
            var mb = f.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = t.InverseTransformPoint(f.transform.TransformPoint(mb.center + new Vector3(mb.size.x * ((i & 1) == 0 ? -0.5f : 0.5f), mb.size.y * ((i & 2) == 0 ? -0.5f : 0.5f), mb.size.z * ((i & 4) == 0 ? -0.5f : 0.5f))));
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
            }
        }
        return b;
    }

    /// <summary>Put a list of models into a place.</summary>
    public static int SpawnAll(Transform parent, List<PlaceModel> list) { int n = 0; foreach (var m in list) if (m.Spawn(parent) != null) n++; return n; }
}
