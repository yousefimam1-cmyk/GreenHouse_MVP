using System.Collections.Generic;
using UnityEngine;

/// <summary>A tree or shrub that stands in the world and which model it really is (MazraaModels.Spawn puts it on "Trees/Sidr_1", "DatePalm/..."). Survives copies.</summary>
public class TreeMark : MonoBehaviour
{
    public static readonly List<TreeMark> All = new List<TreeMark>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { All.Clear(); pending.Clear(); grid.Clear(); }

    // trees do not move: each is filed once by where it stands, so a look only asks the squares around the eye
    private const float Cell = 16f;
    private static readonly List<TreeMark> pending = new List<TreeMark>();
    private static readonly Dictionary<long, List<TreeMark>> grid = new Dictionary<long, List<TreeMark>>();
    private bool filed; private long cell;
    private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
    /// <summary>Files up to "budget" new trees; false while some still wait.</summary>
    public static bool Index(int budget)
    {
        while (pending.Count > 0 && budget-- > 0)
        {
            var t = pending[pending.Count - 1]; pending.RemoveAt(pending.Count - 1); if (t == null) continue;
            Vector3 p = t.transform.position; t.cell = Key(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell)); t.filed = true;
            List<TreeMark> l; if (!grid.TryGetValue(t.cell, out l)) grid[t.cell] = l = new List<TreeMark>(); l.Add(t);
        }
        return pending.Count == 0;
    }
    /// <summary>The filed trees of every square that reaches within r of a point.</summary>
    public static void Near(Vector3 p, float r, List<TreeMark> into)
    {
        into.Clear();
        for (int x = Mathf.FloorToInt((p.x - r) / Cell); x <= Mathf.FloorToInt((p.x + r) / Cell); x++)
            for (int z = Mathf.FloorToInt((p.z - r) / Cell); z <= Mathf.FloorToInt((p.z + r) / Cell); z++)
            { List<TreeMark> l; if (grid.TryGetValue(Key(x, z), out l)) into.AddRange(l); }
    }

    public string species;
    private Vector2 size;   // height above the foot, crown radius (m), measured when somebody first comes near

    public static void Put(GameObject go, string kind)
    {
        if (go == null || !TreeNames.Known(kind)) return;
        var m = go.GetComponent<TreeMark>(); if (m == null) m = go.AddComponent<TreeMark>(); m.species = kind;
    }
    /// <summary>"Trees/Sidr_1" -> Sidr, "DatePalm/DatePalm_Mid" -> DatePalm, anything else null.</summary>
    public static string Species(string model)
    {
        if (string.IsNullOrEmpty(model)) return null; if (model.StartsWith("DatePalm/")) return "DatePalm";
        if (!model.StartsWith("Trees/")) return null; int e = model.LastIndexOf('_'); return e > 6 ? model.Substring(6, e - 6) : model.Substring(6);
    }
    private void OnEnable() { All.Add(this); pending.Add(this); }
    private void OnDisable()
    {
        All.Remove(this); if (!filed) { pending.Remove(this); return; }
        filed = false; List<TreeMark> l; if (grid.TryGetValue(cell, out l)) l.Remove(this);
    }

    public Vector2 Size
    {
        get
        {
            if (size.x > 0f) return size; float top = 0.3f, wide = 0.3f; Vector3 p = transform.position;
            foreach (var r in GetComponentsInChildren<Renderer>()) { var b = r.bounds; top = Mathf.Max(top, b.max.y - p.y); wide = Mathf.Max(wide, (b.size.x + b.size.z) * 0.25f); }
            return size = new Vector2(top, wide);
        }
    }
}
