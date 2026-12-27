using System.Collections.Generic;
using UnityEngine;

/// <summary>A tree or shrub that stands in the world and which model it really is (MazraaModels.Spawn puts it on "Trees/Sidr_1", "DatePalm/..."). Survives copies.</summary>
public class TreeMark : MonoBehaviour
{
    public static readonly List<TreeMark> All = new List<TreeMark>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => All.Clear();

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
    private void OnEnable() => All.Add(this);
    private void OnDisable() => All.Remove(this);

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
