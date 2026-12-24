// Stand-ins for what Scripts/Life/Animals uses beyond the other fakes (same names and signatures as Unity 6).
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace UnityEngine
{
    public partial class Renderer { public bool isVisible => true; }
    public static partial class Mathf { public static float Acos(float v) => (float)Math.Acos(v); }
}

namespace StarterAssets { public partial class FirstPersonController : MonoBehaviour { public float CrouchDrop = 0.7f; } }

/// <summary>Skeletons of the animal models (Tests/Headless/AnimalRigs.json, written by Tools/blender/animals/bake.py) as transforms.</summary>
public static class AnimalRigs
{
    public static Dictionary<string, Transform> Build(string json, Transform root, out Dictionary<string, Vector3> rest)
    {
        // bones with awkward rest rotations and a turned armature node, like an importer makes them
        var j = JObject.Parse(json); var map = new Dictionary<string, Transform>(); rest = new Dictionary<string, Vector3>();
        var arm = new GameObject("Rig").transform; arm.SetParent(root, false); arm.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var left = j.Properties().ToList();
        while (left.Count > 0)
        {   // parents first, whatever the order in the file
            var p = left.First(x => (string)x.Value["parent"] == "" || map.ContainsKey((string)x.Value["parent"])); left.Remove(p);
            var t = new GameObject("b_" + p.Name).transform; string par = (string)p.Value["parent"]; t.SetParent(par == "" ? arm : map[par], false);
            var h = p.Value["head"].Select(x => (float)x).ToArray(); var e = p.Value["tail"].Select(x => (float)x).ToArray(); var hv = new Vector3(h[0], h[1], h[2]); var d = new Vector3(e[0], e[1], e[2]) - hv;
            t.position = root.TransformPoint(hv); t.rotation = root.rotation * Quaternion.LookRotation(d) * Quaternion.Euler(90f, 30f, 0f); map[p.Name] = t; rest[p.Name] = hv;
        }
        return map;
    }
    public static string Json(string id) { var j = JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(FakeEngine.ResourcesRoot, "../../Tests/Headless/AnimalRigs.json"))); return j[id] != null ? j[id].ToString() : null; }
}
